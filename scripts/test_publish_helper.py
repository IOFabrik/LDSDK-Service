import base64
import importlib.util
import os
from pathlib import Path
import stat
import subprocess
import tempfile
import unittest
from unittest.mock import patch

spec = importlib.util.spec_from_file_location('publish_helper', Path(__file__).with_name('publish-helper.py'))
publish = importlib.util.module_from_spec(spec)
spec.loader.exec_module(publish)


class PublishHelperTests(unittest.TestCase):
    def test_rejects_missing_malformed_and_wrong_length_without_invoking_dotnet(self):
        for value in ['', 'not base64!', base64.b64encode(b'too short').decode()]:
            with self.subTest(value=value), patch.dict(os.environ, {publish.SECRET_NAME: value}), \
                    patch.object(subprocess, 'run') as run:
                with self.assertRaises(ValueError):
                    publish.publish_helper(Path('/source'), Path('/output'))
                run.assert_not_called()

    def check_publish(self, fails):
        # Synthetic bytes are passed only to a mocked compiler.
        seed = bytes(range(32))
        staged_paths = []

        def invoke(command, **kwargs):
            self.assertNotIn(publish.SECRET_NAME, kwargs['env'])
            if command[1] == 'publish':
                argument = next(arg for arg in command if arg.startswith('-p:LdsdkSigningKeyFile='))
                key = Path(argument.split('=', 1)[1])
                staged_paths.append(key)
                self.assertEqual(key.read_bytes(), seed)
                self.assertEqual(stat.S_IMODE(key.stat().st_mode), 0o600)
                self.assertNotIn(base64.b64encode(seed).decode(), ' '.join(command))
                if fails:
                    raise subprocess.CalledProcessError(1, command)

        with tempfile.TemporaryDirectory() as root, \
                patch.dict(os.environ, {publish.SECRET_NAME: base64.b64encode(seed).decode()}), \
                patch.object(subprocess, 'run', side_effect=invoke):
            if fails:
                with self.assertRaises(subprocess.CalledProcessError):
                    publish.publish_helper(Path(root), Path(root) / 'output')
            else:
                publish.publish_helper(Path(root), Path(root) / 'output')
        self.assertEqual(len(staged_paths), 1)
        self.assertFalse(staged_paths[0].parent.exists())

    def test_secret_is_staged_privately_and_removed_after_success(self):
        self.check_publish(False)

    def test_secret_is_removed_even_when_compilation_fails(self):
        self.check_publish(True)


if __name__ == '__main__':
    unittest.main()
