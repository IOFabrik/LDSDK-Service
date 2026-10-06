# Automatic Studio 5000 capture

Status: Scope review in progress. Decisions through Q18 and binary distribution in Q20 are confirmed. Q19 and final shared scope confirmation remain open. This is a design document, not an implemented feature.

## Purpose

An engineer continues working in Studio 5000. When Studio finishes saving the selected ACD, ControlZebra exports that saved version, explodes the export, and creates a local revision. The engineer uses the existing timeline to review revisions without a manual export or conversion dialog.

Each automatic revision contains the captured ACD and the exploded files derived from that same saved version. It excludes unrelated changes and a complete L5X file. A newer Studio save must never cause ControlZebra to combine newer ACD bytes with an older export.

## Confirmed scope

### Project selection and lifetime

- Capture is an explicit per-project opt-in for the repository currently open in ControlZebra.
- Monitor one selected ACD inside that repository. Select it automatically when exactly one ACD exists. Otherwise, ask the engineer to choose it once.
- Target Studio 5000 version 32 onward. Version 31 is outside scope. Validate exact Studio and SDK combinations before claiming support.
- Process existing uncaptured contents on enable or reopen unless capture has an explicit persisted pause.
- Continue capture while the app runs, including while minimized. Preserve the current last-window close behavior, which exits the app. Stop on exit and retain pending work for the next open of that repository.
- Before changing projects or branches, stop accepting new events and finish the running capture plus the latest pending save. If capture fails, retain the work and offer an explicit leave-with-pending-work choice.

### Revisions and file ownership

- Finish the running capture. Combine pending saves into the latest saved version.
- Create revisions on the selected branch, including the default branch. Never move a running or recovered job silently to another branch.
- Automatic revisions include only the selected ACD and its generated files. Preserve unrelated working files and staged changes.
- The ACD is authoritative. Capture owns its dedicated generated directory. Unexpected manual edits there pause capture rather than being silently overwritten.
- Store exploded files only. The complete L5X exists temporarily during conversion.
- Revisions remain local. The existing Sync workflow shares them.
- Retain pending work on failure. Retry temporary failures with bounded backoff. Keep the running saved version and the latest pending saved version. A newer verified pending copy may replace an older failed pending copy.

### Existing app actions

- Save Changes routes the selected ACD through capture. It continues saving other changed files through the existing workflow.
- If Undo Last Save removes an automatic revision, pause capture until explicit Resume. Reopening the project does not clear that pause.
- Before an operation replaces or deletes the selected ACD, require the engineer to confirm that Studio has closed that project. Use available checks, but do not require all Studio instances to close solely because project-specific detection is unavailable.
- Confirmation is a workflow requirement. It does not establish automatic proof that Studio has closed the project.

### Helper and source policy

- The executable performs conversion and explosion only. ControlZebra owns capture scheduling and Git.
- Bundle the helper through the managed tools mechanism. Require an existing compatible, activated Studio and SDK installation. Provide prerequisite checks and recovery guidance.
- Keep `LDSDK-Service` private. Its original implementation is closed source. Do not adopt an MIT license for this repository.
- Keep the helper's source private and include the compiled helper in the normal Windows installer for app users. Source privacy does not restrict binary availability in this release.
- Preserve the licenses and notices of reused third-party source. Resolve SDK client binary redistribution before packaging.

## Excluded work

The first release excludes the following work.

- A standalone watcher or Git service independent of ControlZebra.
- Capture after the app exits or a new tray mode.
- Monitoring several ACDs or all enabled repositories concurrently.
- An ACD outside the selected repository or automatic relocation of a Studio project.
- A guaranteed revision for every save during continuous work.
- Incomplete ACD-only automatic revisions.
- Automatic pushing of revisions.
- Changes to the existing viewer for exploded files or reconstruction for visual comparison. Address that in a separate issue.
- Reverse conversion or editing and merging exploded files back into an ACD.
- An assisted SDK installer workflow.

Merging exploded text alone does not update the ACD in this release. Existing non-capture revisions are not automatically guaranteed to contain a matching ACD and exploded representation.

## Architecture

ControlZebra owns project settings, save detection, pending work, repository coordination, Git LFS, revisions, and user-visible status. It passes explicit paths to the helper through CommandRunner. The helper does not infer the current branch, stage files, create commits, or prompt the engineer.

```mermaid
flowchart LR
    S[Studio saves ACD] --> W[ControlZebra capture worker]
    W --> P[Private saved ACD copy]
    P --> H[Conversion and explosion helper]
    H --> X[Private generated files]
    P --> G[Isolated Git revision]
    X --> G
    G --> T[Existing project timeline]
```

The helper's proposed contract accepts an ACD input and a fresh output directory. It returns structured success or failure information, artifact paths, and tool versions. It needs noninteractive execution, cancellation, and a timeout suitable for measured SDK workloads. A zero exit code without the required output is a failure.

The source location of new app integration code remains subject to Q19. The helper is private in either case.

If app integration may be public, place the capture worker and UI changes in the existing app repository. Keep conversion and explosion implementation in this private repository. This matches the existing app build and service ownership.

If all new feature code must remain private, package the capture worker and UI as private app components. They still run within ControlZebra and use its Git runner. The public source build needs a path that works without those components, while the official installer includes them. This adds build and release work and requires a separate integration design.

## Capture flow

1. On enable, establish the selected ACD and a dedicated generated directory. Check the installed SDK, Studio version, activation, Git identity, effective LFS attributes, and output ownership. Complete required repository setup separately from automatic revisions.
2. Watch the ACD's parent directory so in-place writes and atomic replacement saves both trigger capture. Treat file events as a request to inspect the file, not proof of a completed save.
3. Wait until the file can be copied consistently. Record its content hash and retain a private saved-version copy. Detect a save that overlaps the copy and retry. A debounce timer or unchanged timestamp alone is insufficient.
4. Stamp the job with the repository, worktree, branch, and saved-version hash. While it runs, retain only the latest pending saved version.
5. Export the private saved version to a temporary L5X, then explode it into a fresh private directory. Validate required artifacts and the exploded format version. Preserve the captured ACD bytes even if the SDK requires its own writable working copy.
6. Before publication, coordinate with repository mutations and verify the job still belongs to the selected repository and branch. Recheck the current parent revision and generated directory ownership.
7. Create a revision through an isolated Git index using the private ACD and matching generated files. Apply the effective LFS rules to the ACD and store generated text as ordinary Git files. Preserve unrelated staging and a newer live ACD.
8. Publish generated additions and deletions, reconcile only managed paths in the normal index, and refresh the timeline. Use a recoverable publication record so interruption between these steps cannot cause duplicate revisions or overwrite a newer branch.
9. Process the latest pending saved version. Skip duplicate work only when the saved-version hash, conversion settings, tool version, format version, and generated content establish that it is already captured.

The exact publication order requires a Windows implementation test. Conversion runs outside the repository mutation lock. Final validation and publication use that lock.

## Repository coordination and recovery

Extend the existing backend repository coordinator rather than relying on a frontend operation lock. Coordinate capture with Save Changes, branch changes, pull and merge operations, conflict resolution, discard, Undo Last Save, and other operations that alter managed files or repository state.

Before a transition, stop accepting new capture events and freeze the latest pending version. Finish the running capture and that pending version on the original selected branch, then perform the transition. Apply the Studio closure confirmation only when the transition may replace or delete the ACD.

ControlZebra's own file rewrites must not look like Studio saves. Suppress their capture triggers and establish the resulting baseline. Background updates that would replace the ACD must wait for the same closure confirmation as a foreground action.

After an external branch change or unexpected repository mutation, pause and reassess instead of guessing that a file event came from Studio. Git identity checks and expected-parent checks remain necessary because an app mutex cannot control another Git process.

Persist recovery state outside the tracked project tree. Record the job identity, original branch, saved-version hash, artifact hashes, tool and format versions, publication stage, and resulting commit when available. Keep private copies out of commits and application release assets.

On restart, recover publication before scheduling new work. Do not recreate a revision already published by that job. Do not apply an old job's files to a different selected branch. If the engineer leaves with pending work, retain it with its original identity and expose a deliberate recovery action when that repository reopens.

Bound storage and retries. If storage cannot hold a new verified pending copy, report the condition and stop capture rather than deleting the only retained failed version. Do not report completion until publication and index reconciliation finish.

## User experience

Normal saves require no additional dialog. Show capture state and the last completed revision through existing project status surfaces. Avoid a success toast for every Studio save.

When capture falls behind, show that a newer save is waiting. For persistent failures, show the reason in plain language and an appropriate action such as Retry, Resume, or checking prerequisites. Keep raw SDK and Git diagnostics in the existing debug logging path.

Save Changes must not bypass capture for the managed ACD. It must still support saving unrelated changes. Undo Last Save must explain and display the resulting capture pause.

Before the app replaces the selected ACD, ask the engineer to close that Studio project and confirm. This prompt belongs to the repository operation, not to every automatic capture.

## Existing implementation evidence

The review uses ControlZebra commit [`bb0e331`](https://github.com/ControlZebra/controlzebra-oss/tree/bb0e3312fdad1cf6ed92028f996070a0a9f6d4c3) and custom tools commit [`923a967`](https://github.com/ControlZebra/ra-logix-designer-vcs-custom-tools/tree/923a9675a53637515c8a5088ff7eed41a9b3eb82).

- [`FileWatcherService`](https://github.com/ControlZebra/controlzebra-oss/blob/bb0e3312fdad1cf6ed92028f996070a0a9f6d4c3/services/file_watcher_service.go) watches a repository and its immediate subdirectories. Its UI batching is not a save-completion check.
- [`GitService.CommitAll`](https://github.com/ControlZebra/controlzebra-oss/blob/bb0e3312fdad1cf6ed92028f996070a0a9f6d4c3/services/git_service.go) stages the entire repository. `AddFiles` followed by `Commit` can still include unrelated pre-staged files.
- The [`repositoryCoordinator`](https://github.com/ControlZebra/controlzebra-oss/blob/bb0e3312fdad1cf6ed92028f996070a0a9f6d4c3/services/repo_coordinator.go) provides a backend coordination mechanism, but capture requires more mutation paths to participate.
- The [window close handler](https://github.com/ControlZebra/controlzebra-oss/blob/bb0e3312fdad1cf6ed92028f996070a0a9f6d4c3/frontend/src/shared/runtime/window.ts#L51) and [application options](https://github.com/ControlZebra/controlzebra-oss/blob/bb0e3312fdad1cf6ed92028f996070a0a9f6d4c3/main.go#L85), with the pinned Wails behavior, cause last-window close to exit on Windows.
- The reviewed app and custom tools do not detect which project Studio has open. File readability alone does not establish closure.
- The custom tools expose conversion and explosion separately. Their composite Git workflow is unsuitable for the required staging scope and matched saved-version guarantee without further changes.

Scratch Git experiments on macOS demonstrated matched snapshot commits that preserved a newer working ACD and unrelated staged changes. A Git LFS experiment verified that the committed pointer referred to the captured ACD bytes. These experiments did not test the Windows SDK, repository hooks, or crash recovery.

## SDK and packaging gates

Rockwell's [SDK 2.02.00 release notes](https://compatibility.rockwellautomation.com/GeneratedReleaseNote.aspx?v1=66601) require installed Studio versions appropriate to the project, supporting software, and Professional Edition or toolkit activation. This feature targets version 32 onward and requires Windows validation while Studio remains open.

The [custom tools README](https://github.com/ControlZebra/ra-logix-designer-vcs-custom-tools/blob/923a9675a53637515c8a5088ff7eed41a9b3eb82/README.md) specifies SDK 2.2 or later for SDK tests. Its [command project](https://github.com/ControlZebra/ra-logix-designer-vcs-custom-tools/blob/923a9675a53637515c8a5088ff7eed41a9b3eb82/src/L5xCommands/L5xCommands.csproj) references SDK client version `2.*`. Pin and test exact client and installed service versions before release.

The upstream [MIT license](https://github.com/ControlZebra/ra-logix-designer-vcs-custom-tools/blob/923a9675a53637515c8a5088ff7eed41a9b3eb82/LICENSE) governs reused upstream source. It does not establish permission to redistribute the SDK client or installed service. Verify those terms before packaging. Loading a client from the installed SDK is an alternative that still needs a feasibility test.

Package the helper through the current managed tools process, with a pinned version, verified artifact, hidden console behavior, and offline installer support. Determine whether a self-contained .NET package works with the actual SDK dependencies. Do not promise one executable before validating its dependency layout.

Pin the exploded format version for the release. A helper update must not silently migrate a project's format. Preserve upstream dependency checks for protected content. Verify protected-content behavior rather than treating every XML change as a semantic code change.

SDK availability, concurrent use with Studio, and client distribution remain technical release gates. They do not change the confirmed capture ownership or permit an incomplete revision.

## Delivery plan

1. Prove unattended export and explosion on an activated Windows machine while Studio remains open. Test the version 32 onward matrix, locked files, protected content, and large projects. Measure conversion duration and settle timeouts.
2. Build the private conversion helper from pinned dependencies. Establish explicit inputs, structured outputs, artifact validation, cancellation, and failure classification. Resolve client packaging and preserve third-party notices.
3. Add ControlZebra project configuration and a backend capture worker. Implement consistent copies, the running and latest-pending policy, persisted pauses, startup reconciliation, and bounded retry behavior.
4. Add isolated commits, LFS handling, recoverable publication, and backend repository coordination. Integrate branch and project transitions, ACD closure confirmation, and suppression of the app's own file events.
5. Integrate Save Changes, Undo Last Save, status, and recovery into existing providers and UI primitives. Regenerate Wails bindings for exposed Go API changes. Preserve the existing viewer scope.
6. Package the helper according to the confirmed source and binary distribution policy. Validate the installed application end to end, including offline operation and the existing Sync workflow.

## Acceptance criteria

Release requires evidence from the installed Windows application and SDK for the following behaviors.

- A Studio save produces a local revision containing only the captured ACD and its matching generated files on the selected branch.
- Saves faster than export duration still produce completed revisions. The running capture finishes, and pending saves combine into the latest version.
- An atomic replacement save, a locked ACD, or a write during copying cannot produce a mixed saved version.
- The committed LFS pointer and stored object match the captured ACD. Generated text remains ordinary Git content.
- Unrelated staged and unstaged files preserve their contents and staging state.
- Branch and project transitions drain the current captures before switching. A recovered job never publishes on the wrong branch.
- Operations that replace the ACD obtain engineer confirmation and use available checks. Normal captures do not require closing Studio.
- Save Changes preserves the matched ACD workflow and saving other files. Undo Last Save produces a persisted pause until Resume.
- The app's own Git rewrites do not cause capture loops. Unexpected external state changes cause reassessment or a pause.
- A failed export creates no incomplete revision. A newer verified pending save can replace an older failed pending save according to the confirmed retry policy.
- Crash and restart at each publication stage cause neither duplicate commits nor loss of the newer live ACD or unrelated staging.
- Manual generated-file edits pause capture. Generated additions and deletions do not remove unrelated files.
- Minimize keeps capture active. Exit stops it and retains pending work. Reopen recovers and honors persisted pauses.
- Missing prerequisites, timeout, signing or hook failure, LFS failure, and disk exhaustion yield a clear recovery action.
- Capture works offline. Sharing remains under the existing Sync action.

## Remaining scope confirmation

- Q19. May new capture and UI integration code enter ControlZebra's public repository, or must all feature code remain private?

Q20 is confirmed. The compiled helper ships to normal app users while its source remains private.

After Q19, review the complete plan and confirm shared scope. That confirmation finalizes this document without authorizing implementation or a software release.
