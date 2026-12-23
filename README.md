# LDSDK Service

LDSDK Service converts a saved Studio 5000 `.ACD` project into XML and text files that engineers can review in [IOFabrik](https://github.com/IOFabrik/IOFabrik-CE). The Windows x64 helper runs once for each **Generate preview** request. It leaves the original project unchanged.

The helper works on a private copy. It exports that copy to `.L5X` through the Logix Designer SDK, then splits the export into project components. IOFabrik verifies the result and publishes the preview beside the project. The desktop app handles all Git operations.

The helper can also rebuild an `.ACD` from merged project files. It exports the new project again and compares the result with those files before returning it. See [Rebuild an ACD](docs/helper-development.md#rebuild-an-acd).

## Run the core tests

You can test the conversion pipeline without a Rockwell installation or a product signing key. Install Git and .NET SDK 10.0.112 or a compatible patch as specified in [`global.json`](global.json). Run these commands from the repository root.

```sh
git submodule update --init --recursive
dotnet restore tests/LDSDK.Core.Tests/LDSDK.Core.Tests.csproj --locked-mode
dotnet test tests/LDSDK.Core.Tests/LDSDK.Core.Tests.csproj --no-restore
```

The tests use a stand-in for the SDK exporter and real L5X fixtures from the pinned submodule. They check source changes during copying, competing requests, generated files, and manifest signatures.

To test the publishing script with Python 3, run `python3 scripts/test_publish_helper.py`. These tests use synthetic credentials and never invoke the compiler.

## Generate a preview on Windows

The [IOFabrik CE v0.0.1 installer](https://github.com/IOFabrik/IOFabrik-CE/releases/tag/v0.0.1) omits LDSDK Helper. To generate a preview on Windows x64, install the complete helper directory, including `FtspAdapter.exe`, separately. You also need the .NET 10 x64 runtime, an activated Logix Designer SDK, and a compatible version of Studio 5000 Logix Designer.

> [!WARNING]
> Generating a preview for `Controller.ACD` replaces the entire `Controller.preview/` folder, including manual edits and extra files. Back up anything you want to keep before you continue.

1. Save the project in Studio 5000. Use a filename such as `Controller.ACD` or `Controller.acd`. The helper rejects extra dots, as in `Controller.BAK042.ACD`.
2. In IOFabrik, right-click the saved file and select **Generate preview**.
3. After verification, look for [`Controller.preview/`](https://github.com/IOFabrik/IOFabrik-CE/blob/main/docs/technical/infrastructure/ACD%20Pairing.md#generating-a-preview) beside `Controller.ACD`. Generating the preview does not create a Git commit.

## Build and test the Windows helper

Building the executable requires the licensed `RockwellAutomation.LogixDesigner.CSClient` package at version `2.1.974` and an approved product signing key. The build fails if the key is missing or you supply a test key.

Follow the [build and test guide](docs/helper-development.md) to publish the helper and run the [Windows smoke test](tests/windows/Invoke-HelperSmoke.ps1) against the [offline ACD examples](acd-examples/). The script records the results in `helper-smoke.json`.

## Integrate the helper

[Protocol v4](https://github.com/IOFabrik/IOFabrik-CE/blob/main/docs/technical/infrastructure/LDSDK%20Helper%20Protocol.md) defines the JSON request and response. Each request needs a fresh operation directory and an absolute path to `request.json`.

```text
LDSDK.Helper.exe --request <absolute-path-to-request.json>
```

The helper reports `copy`, `export`, and `explode` as JSON progress records on standard output. A rebuild reports `reconstruct`, `build`, `export`, and `explode`. On success, `result.json` points to the generated files and includes a [schema 2 manifest](https://github.com/IOFabrik/IOFabrik-CE/blob/main/docs/technical/infrastructure/Signed%20Preview%20Format.md). Its Ed25519 signature covers the captured source digest and the inventory of generated files.

Run one export at a time. A second request for the same Windows user returns `busy` before copying the source. The [SDK concurrency study](docs/sdk-concurrency.md) documents intermittent failures during parallel exports.

## Design and history

- The [glossary](GLOSSARY.md) defines the project and preview terminology.
- The [implementation phases](docs/implementation-phases.md) and [manual conversion and merge design](docs/manual-conversion-and-merge.md) record earlier proposals for releases and managed merges.
- The [earlier automatic capture plan](docs/automatic-capture.md) and [decision records](docs/adr/) document the original design.

## License

IOFabrik licenses all material it owns in this repository under the [GNU Affero General Public License](LICENSE), version 3 or, at your option, any later version (`AGPL-3.0-or-later`).

Third-party components retain their own licenses, including [Rockwell Automation's custom tools](https://github.com/IOFabrik/ra-logix-designer-vcs-custom-tools/blob/923a9675a53637515c8a5088ff7eed41a9b3eb82/LICENSE). Check Rockwell's separate SDK terms before redistributing any SDK binaries.
