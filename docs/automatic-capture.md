# Automatic Studio 5000 capture

Status: Design in progress. Scope decisions through Q18 are confirmed. The boundary between private helper code and public app integration, binary distribution, and final scope confirmation remain open. This document does not authorize implementation.

## Intended experience

An engineer opens a project in ControlZebra and continues working in Studio 5000. After Studio finishes saving the ACD, ControlZebra exports that saved version, explodes the export, and creates an automatic revision. The engineer can review revisions through the existing timeline without a conversion dialog or a manual export step.

## Confirmed requirements

- Monitor only the project currently open in ControlZebra.
- Finish the running capture and combine pending saves into the latest saved version. Do not discard the running capture just because another save arrives.
- Create automatic revisions on the currently selected branch.
- Include the selected ACD and its generated files only. Preserve unrelated working files and staged changes.
- Store exploded files without a complete L5X file.
- Defer changes to the existing viewer for the exploded structure to a separate issue.
- Support one selected ACD per open repository.
- Let the executable perform conversion and explosion only. ControlZebra owns capture and Git.
- Require the engineer to confirm that Studio has closed the project before operations that replace its ACD. Use available checks. Do not require all Studio instances to close merely because project-specific detection is unavailable.
- Retain a pending capture when export fails. Do not create an incomplete ACD-only automatic revision.
- Process existing uncaptured changes when capture is enabled or the project reopens.
- Target Studio 5000 version 32 onward. Exclude version 31.
- Create local revisions only. Use the existing Sync workflow to share them.
- Continue capture while ControlZebra runs, including while minimized. Stop on application exit and retain pending work for the next open of that repository. Preserve the existing window close behavior.
- Enable capture once per project. Require the selected ACD inside the repository. Select it automatically if exactly one ACD exists, otherwise let the engineer select it.
- Before changing projects or branches, pause new events and finish the running capture plus the latest pending save. On failure, retain pending work and offer an explicit leave-with-pending-work choice.
- Route the selected ACD through capture when Save Changes runs. Preserve saving other files through the existing workflow.
- If Undo Last Save removes an automatic revision, pause capture until explicit Resume. Preserve that pause across reopening the project.
- Retry temporary failures with bounded backoff. Keep the running version and the latest pending version. A newer verified pending copy may replace an older failed pending copy. Persistent failures need a recovery action.
- Treat the ACD as authoritative and the generated directory as owned by capture. Pause on unexpected manual edits to generated files.
- Exclude reverse conversion and editing or merging exploded files back into the ACD from the first release.
- Keep this repository private and its original implementation closed source. Do not adopt MIT for this repository. Preserve upstream licenses and notices when reusing third-party code.
- Bundle the conversion helper through managed tools. Require an existing compatible, activated Studio and SDK installation. Provide prerequisite checks and recovery guidance. Exclude an SDK installer workflow.

The ACD and the exploded files in a revision must represent the same saved version. A new save during conversion must never produce a revision that combines the newer ACD with the older export.

## What the existing code establishes

The review uses ControlZebra commit [`bb0e331`](https://github.com/ControlZebra/controlzebra-oss/tree/bb0e3312fdad1cf6ed92028f996070a0a9f6d4c3) and custom tools commit [`923a967`](https://github.com/ControlZebra/ra-logix-designer-vcs-custom-tools/tree/923a9675a53637515c8a5088ff7eed41a9b3eb82).

ControlZebra's [`FileWatcherService`](https://github.com/ControlZebra/controlzebra-oss/blob/bb0e3312fdad1cf6ed92028f996070a0a9f6d4c3/services/file_watcher_service.go) watches one repository and its immediate subdirectories. Its UI event batching does not prove that Studio has completed a save. A capture worker needs to monitor the selected ACD's parent directory and handle replacement saves.

[`GitService.CommitAll`](https://github.com/ControlZebra/controlzebra-oss/blob/bb0e3312fdad1cf6ed92028f996070a0a9f6d4c3/services/git_service.go) stages every changed file. `AddFiles` followed by `Commit` still commits unrelated files already in Git's index. Automatic capture therefore needs a commit path that excludes unrelated staging.

The [`repositoryCoordinator`](https://github.com/ControlZebra/controlzebra-oss/blob/bb0e3312fdad1cf6ed92028f996070a0a9f6d4c3/services/repo_coordinator.go) already serializes some repository mutations. Capture publication must coordinate with commits and operations that change the branch, index, or ACD contents.

Closing ControlZebra's last Windows window exits the application. The reviewed app and custom tools do not detect which ACD Studio has open. A project-specific closure check remains unproven. File readability alone does not establish that Studio has closed the project. The chosen workflow therefore requires engineer confirmation with available checks rather than claiming automatic proof of closure.

The custom tools expose conversion and explosion separately. The proposal reuses their conversion and explosion code while ControlZebra continues to own Git operations. The upstream composite Git command is unsuitable for the confirmed scope without further changes.

## Confirmed division of responsibility

ControlZebra owns the selected project, capture settings, save detection, pending work, repository coordination, Git LFS, revisions, and user-visible status. The new executable accepts explicit paths, converts a private ACD copy, and produces exploded files in a private output directory.

The executable runs without prompts and returns a structured result with its output paths, versions, and failure information. It must verify that the expected artifacts exist. A successful process exit alone does not establish a successful capture.

The executable is a conversion helper rather than an independent capture service. ControlZebra invokes it through CommandRunner and supplies explicit paths for the selected project. Its process lifetime does not determine which repository or branch receives a revision.

The helper can use a temporary complete L5X during conversion. Only the ACD and exploded files enter the automatic revision.

## Proposed capture flow

1. When the engineer enables capture, record the selected ACD and the generated directory. Check the SDK, Studio version, activation, Git identity, Git LFS attributes, and output ownership.
2. After a save event, or when opening an enabled project with uncaptured changes, wait for the ACD to become readable and stable. Honor a persisted pause before scheduling capture. Create a private copy and record its content hash. Detect a save that overlaps the copy and retry rather than treating a timer as proof.
3. Export that private ACD to a temporary L5X file. Explode it into a fresh private directory and validate the result. The complete L5X is temporary and does not enter the revision.
4. Stamp the capture with its repository, branch, and saved-version hash. Before publication, check the selected repository and branch again. Coordinate publication with other repository mutations. Do not move an older job silently to a newly selected branch.
5. Create a revision from the private ACD and its matching generated files. Use an isolated Git index based on the current parent revision. Preserve unrelated staging and a newer ACD that Studio has saved in the working directory.
6. Publish the generated files, refresh ControlZebra's timeline, and process the latest pending saved version. Record enough state to recover if publication stops partway through.

The exact publication order and recovery protocol require implementation validation. Conversion can run outside the repository mutation lock. The final checks and publication need that lock.

## Decisions from the first scope round

The engineer confirmed conversion and explosion only, one selected ACD, and ControlZebra ownership of capture and Git. A running capture finishes while pending saves combine into the latest version.

Operations that replace the ACD require the Studio project to be closed. Export failures retain pending work. Enabling capture or reopening the project processes existing uncaptured changes. Automatic revisions remain local, and the support target begins at Studio version 32.

## Scope decisions still open

The closed source decision opens two integration questions.

- Q19. May capture and UI integration code enter ControlZebra's public app repository, or must all new feature implementation stay private?
- Q20. May the compiled helper ship in the normal Windows installer, or must access to the executable also be restricted?

The next frontier depends on those answers. Final scope confirmation follows a review of the complete plan, including recovery and release prerequisites.

## SDK and distribution constraints

Rockwell's [SDK 2.02.00 release notes](https://compatibility.rockwellautomation.com/GeneratedReleaseNote.aspx?v1=66601) require Windows, installed Studio versions appropriate to the project, and Professional Edition or toolkit activation. The SDK supports projects from version 31 onward, but this feature targets version 32 onward. Exact supported combinations still require Windows testing while Studio remains open.

The [custom tools README](https://github.com/ControlZebra/ra-logix-designer-vcs-custom-tools/blob/923a9675a53637515c8a5088ff7eed41a9b3eb82/README.md) specifies SDK 2.2 or later for its SDK tests. Its [command project](https://github.com/ControlZebra/ra-logix-designer-vcs-custom-tools/blob/923a9675a53637515c8a5088ff7eed41a9b3eb82/src/L5xCommands/L5xCommands.csproj) references SDK client version `2.*`. The release must pin and test exact package and installed SDK versions rather than infer compatibility from these labels.

The upstream [MIT license](https://github.com/ControlZebra/ra-logix-designer-vcs-custom-tools/blob/923a9675a53637515c8a5088ff7eed41a9b3eb82/LICENSE) covers that source. SDK binary redistribution terms remain unverified. The closed source decision applies to original implementation code. It does not replace upstream licenses or establish SDK binary redistribution rights. This repository contains no SDK packages, customer ACD files, or activation material.

## Proposed delivery sequence

1. Prove unattended conversion on Windows while Studio remains open. Measure export duration, test repeated saves, and verify the Studio version 32 onward support matrix.
2. Build and package the conversion executable from a pinned custom tools version. Define explicit inputs, structured results, cancellation, and timeouts.
3. Add ControlZebra project settings and a backend worker that holds one running capture and the latest pending save, as confirmed in the first scope round.
4. Implement isolated commits, Git LFS handling, branch coordination, and recovery. Prevent ControlZebra's own repository operations from triggering capture loops.
5. Add status and recovery actions in ControlZebra. Test the complete Studio save to timeline experience and ship the Windows helper through the existing managed tools mechanism.

## Evidence and release checks

Scratch Git experiments have demonstrated that an isolated index can commit the captured ACD with its generated files while preserving a newer working ACD and unrelated staged changes. A Git LFS experiment also verified that the committed pointer refers to the captured ACD bytes. These experiments ran on macOS. They do not establish Windows SDK behavior or crash recovery.

Before release, verify the following behaviors with the actual Windows application and SDK.

- Saving repeatedly during export eventually produces revisions without mixed ACD and generated versions.
- An atomic replacement save, a locked ACD, and a save during the snapshot copy each have a defined outcome.
- Revisions contain the ACD through the intended LFS attributes and contain generated text as ordinary Git files.
- Unrelated staged and unstaged files retain their contents and staging state.
- A concurrent branch change or repository update cannot publish a capture onto the wrong branch or trigger a capture loop.
- An export failure, a process crash, or a restart never reports an incomplete capture as a completed revision.
- Generated file additions and deletions reflect the current capture without removing unrelated files.
- Offline work and subsequent Sync follow the confirmed sharing policy.

The final implementation plan and acceptance criteria will replace the open decisions after the scope interview and shared scope confirmation.
