# Build and test the manual-generation helper

The helper is a private conversion worker. Protocol v2 (helper 0.2.0) reports the SHA-256 and byte size of the private ACD snapshot actually exported, plus a sorted complete output inventory. The app independently verifies these bytes and writes its pairing manifest. Its app-facing contract and validator are maintained in `IOFabrik/IOFabrik-CE`, under `internal/ldsdkprotocol` and `docs/technical/infrastructure/LDSDK Helper Protocol.md`.

## Scope

The worker accepts one explicit request, validates the Phase 1 filename rule and physical paths, takes one ordinary ACD copy, exports through the installed SDK, and calls `L5xExploder.Explode` directly with `L5xDefaultConfig.DefaultConfig`, default serialization options and the vendor persistence service. Later changes to the live ACD are irrelevant to that invocation.

One share-denying per-user lock refuses competing helper processes without copying or queuing. An SDK interruption record survives uncertain failures and forced termination. Deterministic project disposal clears it. No reset command is provided until safe recovery can be established. The worker does not stage, commit, publish a preview folder, set Windows Hidden, or change repository rules.

The agreed manual MVP uses repository-local inputs, one active operation without a queue, blocking progress without cancellation, and ordinary Save Changes afterward. Older phase documents still contain broader proposals; they are not the implementation profile for this worker.

## Source and dependency pins

- `vendor/custom-tools` is a Git submodule pinned to `923a9675a53637515c8a5088ff7eed41a9b3eb82`.
- `LDSDK.Vendor.csproj` compiles the unmodified `L5xploderLib` sources with their original target framework and exact `YamlDotNet` dependency. This wrapper owns the dependency lock and build directories, leaving upstream source unchanged.
- `RockwellAutomation.LogixDesigner.CSClient` is pinned to `2.1.974`. Obtain that package from a licensed local SDK installation; it is not committed here or assumed to be on public NuGet.
- NuGet lock files pin transitive package versions and content hashes. Restore in locked mode for repeatable builds.
- `global.json` selects .NET SDK `10.0.112` with patch roll-forward. The framework-dependent Windows build requires an installed .NET 10 runtime.

Initialize the pinned submodule:

```bash
git submodule update --init --recursive
```

Keep SDK packages in a private directory outside this checkout. From the repository root, restore and cross-publish on the development machine:

```bash
dotnet restore src/LDSDK.Helper/LDSDK.Helper.csproj --locked-mode \
  --source /absolute/path/to/local-sdk-feed \
  --source https://api.nuget.org/v3/index.json
dotnet publish src/LDSDK.Helper/LDSDK.Helper.csproj --no-restore \
  -c Release -r win-x64 --self-contained false -o artifacts/publish/win-x64
```

Transfer the entire published directory, including `FtspAdapter.exe` and `notices/custom-tools-LICENSE.txt`. The SDK package's own build target alone does not include its adapter in publish output, so the helper project explicitly includes it. A single executable is insufficient. Client/runtime redistribution terms and offline installer integration are not established by a successful local publish.

## SDK-free tests

```bash
dotnet restore tests/LDSDK.Core.Tests/LDSDK.Core.Tests.csproj --locked-mode
dotnet test tests/LDSDK.Core.Tests/LDSDK.Core.Tests.csproj --no-restore
```

These tests inject an exporter and exercise copy semantics, source changes after copying, refusal before copying when busy, conservative interruption, disposal failures, path validation, stale artifacts, atomic result writes, Structured Text metadata and the vendor's protected-AOI dependency checks. They require no Rockwell SDK installation or client package.

## Windows SDK checks

Use only approved offline ACD examples. After transferring the helper and fixtures, run:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File tests\windows\Invoke-HelperSmoke.ps1 `
  -HelperDirectory C:\Tests\helper `
  -FixtureDirectory C:\Tests\fixtures `
  -ReportDirectory C:\Tests\results
```

The script verifies all three included ACD samples, unchanged original hashes, expected output, temporary-file cleanup, source changes after copying, competing independent helper processes, Windows junction refusal, a locked-source copy failure and refusal with an injected interruption record. It removes only that test-owned record afterward. Its report includes timings and a SHA-256 manifest of the complete tested payload. A three-minute test bound leaves a timed-out helper alive with its operation guard; it does not pretend that killing it establishes SDK cleanup.

This is helper CLI coverage. It does not establish app GUI behavior, publication rollback, Git-byte preservation, Hidden attributes, normal app exit waiting, managed-tool checksums or installed release readiness. Those remain app integration and release tests.

Source capture opens the live ACD with `FileShare.Read` for the duration of copying, then releases it before SDK export. The private copy is hashed before export and checked again after confirmed SDK cleanup. A modified private copy returns `sourceChanged` without provenance/output. This does not lock Studio during the long export; later live saves are distinct snapshots. Windows/Studio race coverage must accompany deployment.
