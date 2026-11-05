#!/usr/bin/env python3
"""Cross-publish using the private LDSDK_SIGNING_SEED_BASE64 environment secret."""

import argparse
import base64
import binascii
import os
from pathlib import Path
import subprocess
import tempfile

SECRET_NAME = 'LDSDK_SIGNING_SEED_BASE64'


def publish_helper(root, output, restore=True):
    environment = dict(os.environ)
    encoded = environment.pop(SECRET_NAME, '')
    try:
        seed = base64.b64decode(encoded, validate=True)
    except (ValueError, binascii.Error):
        raise ValueError(f'{SECRET_NAME} must contain a Base64-encoded 32-byte seed.') from None
    if len(seed) != 32:
        raise ValueError(f'{SECRET_NAME} must contain a Base64-encoded 32-byte seed.')
    project = root / 'src/LDSDK.Helper/LDSDK.Helper.csproj'
    if restore:
        subprocess.run(['dotnet', 'restore', str(project), '--locked-mode', '--disable-parallel'],
                       cwd=root, env=environment, check=True)
    with tempfile.TemporaryDirectory(prefix='iofabrik-helper-signing-') as private:
        key = Path(private) / 'seed.bin'
        descriptor = os.open(key, os.O_WRONLY | os.O_CREAT | os.O_EXCL, 0o600)
        with os.fdopen(descriptor, 'wb') as staged:
            staged.write(seed)
        subprocess.run(['dotnet', 'publish', str(project), '--no-restore', '-c', 'Release',
                        '-r', 'win-x64', '--self-contained', 'false', '-m:1',
                        '-p:UseSharedCompilation=false', f'-p:LdsdkSigningKeyFile={key}',
                        '-o', str(output)], cwd=root, env=environment, check=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--output', type=Path)
    parser.add_argument('--no-restore', action='store_true')
    args = parser.parse_args()
    root = Path(__file__).resolve().parents[1]
    output = (args.output or root / 'artifacts/publish/win-x64').resolve()
    try:
        publish_helper(root, output, restore=not args.no_restore)
    except ValueError as error:
        parser.error(str(error))


if __name__ == '__main__':
    main()
