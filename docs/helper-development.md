# Build and test the manual-generation helper

LDSDK Helper 0.4.0 implements protocol v4, which adds the `rebuild` operation. It returns an Ed25519-signed schema 2 manifest that identifies the captured ACD, every generated file, the export configuration, and the generator. The helper writes the prescribed `.gitattributes` and authenticates it with the generated files. The app verifies signature and bytes, sets only the mutable source locator, and publishes the record. The public contract, canonical signing format, reference vectors and verifier live in `IOFabrik/IOFabrik-CE`, under `internal/acdpair`, `internal/ldsdkprotocol`, and `docs/technical/infrastructure/Signed Preview Format.md`. There is no unsigned fallback or legacy-manifest migration.

## Scope

The worker accepts one explicit request, validates the Phase 1 filename rule and physical paths, captures a private ACD copy with bounded retries, exports through the installed SDK, and calls `L5xExploder.Explode` directly with `L5xDefaultConfig.DefaultConfig`, default serialization options and the vendor persistence service. Later changes to the live ACD are irrelevant to that invocation.

One share-denying per-user lock refuses competing helper processes without copying or queuing. After normal completion and confirmed SDK cleanup, a new request can use a fresh private copy. Windows releases the lock when the helper exits, but lock availability alone does not prove SDK cleanup after interruption. Keep production SDK work serialized; the [SDK concurrency study](sdk-concurrency.md) records the vendor restriction and reproduced export failures. The worker does not stage, commit, publish a preview folder, set Windows Hidden, or change repository rules.

The agreed manual MVP uses repository-local inputs, one active operation without a queue, blocking progress without cancellation, and ordinary Save Changes afterward. Older phase documents still contain broader proposals; they are not the implementation profile for this worker.

## Rebuild an ACD

The `rebuild` operation builds a new ACD from exploded project files. IOFabrik copies the merged files into `input` inside the operation directory, so nothing else can edit them during the build. The helper then runs four stages:

| Stage | Work | Failure codes |
| --- | --- | --- |
| `reconstruct` | Check the input and join it into a private L5X | `invalidInput` |
| `build` | Save the L5X as `rebuilt.ACD` through the SDK | `buildFailed`, `invalidBuild`, `versionUnavailable` |
| `export` | Export the new ACD to L5X | `exportFailed`, `invalidExport` |
| `explode` | Split the export and compare it with the input | `explodeFailed`, `contentDiffers`, `sourceChanged` |

The operation runs under the same per-user lock as preview generation. A failed rebuild returns no ACD.

The comparison covers every file under `RSLogix5000Content`. It ignores `ProjectCreationDate`, which the SDK sets for each new ACD. Any other readable difference returns `contentDiffers` with the affected paths in `differences`. A successful result can still list content in `unchecked`:

- A file path means that its encoded content differs. The SDK encodes protected content again, so different bytes do not show whether the content changed.
- `safetyLock` means that the input holds a safety lock or signature. The new ACD may not keep it.

A matching result shows that the ACD represents the input. It does not show that the project verifies in Studio 5000. In a round-trip test, the SDK built an ACD without errors after a referenced tag file was removed, and Studio 5000 then reported seven errors. An engineer must verify the ACD in Studio 5000 before using it.

On success, `rebuilt.ACD` stays in the operation directory and the signed manifest identifies its bytes. The caller deletes the directory after use.

## Source and dependency pins

- `vendor/custom-tools` is a Git submodule pinned to `923a9675a53637515c8a5088ff7eed41a9b3eb82`.
- `LDSDK.Vendor.csproj` compiles the unmodified `L5xploderLib` sources with their original target framework. It pins `YamlDotNet` to `18.1.2` instead of the upstream `18.1.0`, which is affected by [GHSA-r5w3-c3gf-w53h](https://github.com/advisories/GHSA-r5w3-c3gf-w53h). This wrapper owns the dependency lock and build directories, leaving upstream source unchanged.
- `RockwellAutomation.LogixDesigner.CSClient` is pinned to `2.1.974`. Obtain that package from a licensed local SDK installation; it is not committed here or assumed to be on public NuGet.
- `BouncyCastle.Cryptography` is pinned to `2.7.0` for pure, deterministic Ed25519 signing. Its MIT notice is included in published output. Go verification uses the standard library.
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
  -c Release -r win-x64 --self-contained false \
  -p:LdsdkSigningKeyFile=/private/temporary/signing-seed.bin \
  -o artifacts/publish/win-x64
```

Every helper executable build requires `LdsdkSigningKeyFile`, a raw 32-byte Ed25519 seed staged privately from the release credential store. The build compares its SHA-256 with the approved product fingerprint in the helper project and embeds it as `LDSDK.SigningSeed`. Missing or different credentials fail the build, including the published RFC test credential. Keep the staged file outside source and remove it after building. Never print its contents or place it in command arguments, build logs, docs, scripts, or source control. The public app contains only the matching public key. The distributed helper binary contains the seed. The threat model excludes key extraction and patched binaries.

The GitHub Actions secret `LDSDK_SIGNING_SEED_BASE64`
stores the approved seed as Base64. Map it to the environment variable with the
same name in a trusted build job. Use an Actions secret rather than a repository
variable. Local builds can obtain the same value from their private credential
store and supply it through the environment.

```bash
# LDSDK_SIGNING_SEED_BASE64 must already be supplied by the credential store.
python3 scripts/publish-helper.py --output artifacts/publish/win-x64
```

The script restores locked dependencies, stages the decoded seed with private
permissions, removes it after publishing even on failure, and excludes the
secret environment variable from compiler subprocesses. The licensed SDK client
package must still be available from the local cache or a configured private
feed. GitHub does not expose stored Actions secret values for local download;
retain the original in a private credential store for local builds.

On rotation, provision a new credential securely, update the approved fingerprint and public verifier trust together, retain old public keys for historical verification, and update the pinned helper payload. Revocation is an explicit app trust-policy update; offline users receive it through an app update. Never substitute a test key for a missing release key. SDK-free tests inject their signer without building the helper executable.

Transfer the entire published directory. The helper project includes `FtspAdapter.exe` because the SDK package omits the adapter during publication. Keep the following files in `notices/`.

- `LDSDK-Service-LICENSE.txt` contains the [repository license](../LICENSE). The [license grant](../README.md#license) covers material that IOFabrik owns.
- `custom-tools-LICENSE.txt` contains the Rockwell Automation custom tools license.
- `BouncyCastle-LICENSE.md` contains the Bouncy Castle license.

Check the SDK client and runtime redistribution terms before packaging. A successful local build does not verify installer compatibility.

## SDK-free tests

```bash
dotnet restore tests/LDSDK.Core.Tests/LDSDK.Core.Tests.csproj --locked-mode
dotnet test tests/LDSDK.Core.Tests/LDSDK.Core.Tests.csproj --no-restore
```

These tests inject an exporter and exercise copy semantics, source changes after copying, refusal before copying when busy, retry after interruption, disposal failures, path validation, stale artifacts, atomic result writes, Structured Text metadata and the vendor's protected-AOI dependency checks. They require no Rockwell SDK installation or client package.

## Windows SDK checks

The [SDK concurrency study](sdk-concurrency.md) records verified behavior for client `2.1.974` and server `2.1.974.0`. Successful simultaneous-open trials coexist with intermittent concurrent-export CRC failures. They do not establish a supported parallel conversion mode.

Use only approved offline ACD examples. After transferring the helper and fixtures, run:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File tests\windows\Invoke-HelperSmoke.ps1 `
  -HelperDirectory C:\Tests\helper `
  -FixtureDirectory C:\Tests\fixtures `
  -ReportDirectory C:\Tests\results
```

The script verifies all three included ACD samples, a rebuild from each generated preview, refusal of damaged project files, unchanged original hashes, expected output, temporary-file cleanup, source changes after copying, competing independent helper processes, Windows junction refusal, capture with an idle writable handle, and an exclusively locked-source copy failure. Its report includes timings and a SHA-256 manifest of the complete tested payload. A bound of three minutes for each export and ten minutes for each rebuild leaves a timed-out helper alive with its operation guard; it does not pretend that killing it establishes SDK cleanup.

This is helper CLI coverage. It does not establish app GUI behavior, publication rollback, Git-byte preservation, Hidden attributes, normal app exit waiting, managed-tool checksums or installed release readiness. Those remain app integration and release tests.

Source capture opens the live ACD for read access with `FileShare.ReadWrite | FileShare.Delete`, so Studio can retain a writable handle between saves. Each attempt compares the complete source hash before copying, the private copy's hash, and a fresh read of the named source. All source passes use the length sampled at the start of that attempt. They read at most that many bytes plus one byte to detect growth, and copy at most the sampled length. Early EOF, extra data, and changed lengths discard the attempt. This bounds capture bytes when a writer keeps appending, but does not impose a timeout on slow I/O. Windows volume and file IDs detect replacement even when bytes and timestamps match. Physical paths are checked again around source opens. A changed capture is discarded and retried, with at most three attempts and a 75 ms pause between attempts. Exhausted changes return `sourceChanged` without calling the SDK. An exclusive source lock still returns `copyFailed`.

These checks detect observed edits and replacement. They do not prove an atomic snapshot or a completed Studio save. A writer can pause with incomplete application data between writes. Users must save their changes before generation, and concurrent Studio saves require Windows validation. No source handle remains open during SDK export. The private copy is hashed again after confirmed SDK cleanup, and a modified private copy returns `sourceChanged` without provenance/output. Later live saves remain distinct from the exported private copy.
