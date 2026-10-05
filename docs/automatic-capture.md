# Automatic Studio 5000 capture

Status: Design in progress. The requirements below are confirmed, but the proposed architecture and open decisions still need scope confirmation. This document does not authorize implementation.

## Intended experience

An engineer opens a project in ControlZebra and continues working in Studio 5000. After Studio finishes saving the ACD, ControlZebra exports that saved version, explodes the export, and creates an automatic revision. The engineer can review revisions through the existing timeline without a conversion dialog or a manual export step.

## Confirmed requirements

- Monitor only the project currently open in ControlZebra.
- Combine pending saves into the latest saved version rather than promising one revision for every save.
- Create automatic revisions on the currently selected branch.
- Include the selected ACD and its generated files only. Preserve unrelated working files and staged changes.
- Store exploded files without a complete L5X file.
- Defer changes to the existing viewer for the exploded structure to a separate issue.

The ACD and the exploded files in a revision must represent the same saved version. A new save during conversion must never produce a revision that combines the newer ACD with the older export.

## What the existing code establishes

The review uses ControlZebra commit [`bb0e331`](https://github.com/ControlZebra/controlzebra-oss/tree/bb0e3312fdad1cf6ed92028f996070a0a9f6d4c3) and custom tools commit [`923a967`](https://github.com/ControlZebra/ra-logix-designer-vcs-custom-tools/tree/923a9675a53637515c8a5088ff7eed41a9b3eb82).

ControlZebra's [`FileWatcherService`](https://github.com/ControlZebra/controlzebra-oss/blob/bb0e3312fdad1cf6ed92028f996070a0a9f6d4c3/services/file_watcher_service.go) watches one repository and its immediate subdirectories. Its UI event batching does not prove that Studio has completed a save. A capture worker needs to monitor the selected ACD's parent directory and handle replacement saves.

[`GitService.CommitAll`](https://github.com/ControlZebra/controlzebra-oss/blob/bb0e3312fdad1cf6ed92028f996070a0a9f6d4c3/services/git_service.go) stages every changed file. `AddFiles` followed by `Commit` still commits unrelated files already in Git's index. Automatic capture therefore needs a commit path that excludes unrelated staging.

The [`repositoryCoordinator`](https://github.com/ControlZebra/controlzebra-oss/blob/bb0e3312fdad1cf6ed92028f996070a0a9f6d4c3/services/repo_coordinator.go) already serializes some repository mutations. Capture publication must coordinate with commits and operations that change the branch, index, or ACD contents.

The custom tools expose conversion and explosion separately. The proposal reuses their conversion and explosion code while ControlZebra continues to own Git operations. The upstream composite Git command is unsuitable for the confirmed scope without further changes.

## Proposed division of responsibility

ControlZebra owns the selected project, capture settings, save detection, pending work, repository coordination, Git LFS, revisions, and user-visible status. The new executable accepts explicit paths, converts a private ACD copy, and produces exploded files in a private output directory.

The executable runs without prompts and returns a structured result with its output paths, versions, and failure information. It must verify that the expected artifacts exist. A successful process exit alone does not establish a successful capture.

This division reuses ControlZebra's managed executable packaging and CommandRunner. A Windows service independent of ControlZebra would introduce a second owner for project selection and Git operations. Whether this repository supplies only the conversion executable remains an open decision.

## Proposed capture flow

1. When the engineer enables capture, record the selected ACD and the generated directory. Check the SDK, Studio version, activation, Git identity, Git LFS attributes, and output ownership.
2. After a save event, wait for the ACD to become readable and stable. Create a private copy and record its content hash. Detect a save that overlaps the copy and retry rather than treating a timer as proof.
3. Export that private ACD to a temporary L5X file. Explode it into a fresh private directory and validate the result. The complete L5X is temporary and does not enter the revision.
4. Before publication, check the selected repository and branch again. Coordinate publication with other repository mutations. Do not move an older job silently to a newly selected branch.
5. Create a revision from the private ACD and its matching generated files. Use an isolated Git index based on the current parent revision. Preserve unrelated staging and a newer ACD that Studio has saved in the working directory.
6. Publish the generated files, refresh ControlZebra's timeline, and process the latest pending saved version. Record enough state to recover if publication stops partway through.

The exact publication order and recovery protocol require implementation validation. Conversion can run outside the repository mutation lock. The final checks and publication need that lock.

## Scope decisions still open

1. Should the executable perform conversion only, or own watching and Git as a standalone service?
2. If saves arrive faster than export finishes, should the running matched capture finish before the latest pending capture starts? Discarding every superseded job can prevent all revisions during continuous work.
3. Should the first release monitor one selected ACD per repository or several ACDs?
4. What happens when a branch change, pull, discard, or merge replaces an ACD while Studio still holds the old project in memory? Its next save could overwrite the newly selected branch's file.
5. If export fails, should ControlZebra retain a pending matched capture or create an incomplete ACD-only revision?
6. On enable or reopen, should ControlZebra capture uncaptured file contents or wait for another Studio save?
7. Which Studio versions belong in the release support matrix?
8. Should automatic revisions remain local until the existing Sync action, or also trigger a push?

Later questions depend on those answers. They include application close behavior, branch changes during a running capture, recovery retention, generated file ownership, helper distribution, and acceptance criteria.

## SDK and distribution constraints

Rockwell's [SDK 2.02.00 release notes](https://compatibility.rockwellautomation.com/GeneratedReleaseNote.aspx?v1=66601) require Windows, installed Studio versions appropriate to the project, and Professional Edition or toolkit activation. They support projects from version 31 onward. The version 31 limitation allows only one such project open across running applications, which may conflict with an export while Studio remains open.

The [custom tools README](https://github.com/ControlZebra/ra-logix-designer-vcs-custom-tools/blob/923a9675a53637515c8a5088ff7eed41a9b3eb82/README.md) specifies SDK 2.2 or later for its SDK tests. Its [command project](https://github.com/ControlZebra/ra-logix-designer-vcs-custom-tools/blob/923a9675a53637515c8a5088ff7eed41a9b3eb82/src/L5xCommands/L5xCommands.csproj) references SDK client version `2.*`. The release must pin and test exact package and installed SDK versions rather than infer compatibility from these labels.

The upstream [MIT license](https://github.com/ControlZebra/ra-logix-designer-vcs-custom-tools/blob/923a9675a53637515c8a5088ff7eed41a9b3eb82/LICENSE) covers that source. SDK binary redistribution terms remain unverified. This repository publishes no SDK packages, customer ACD files, or activation material.

## Proposed delivery sequence

1. Prove unattended conversion on Windows while Studio remains open. Measure export duration, test repeated saves, and settle the Studio version support matrix.
2. Build and package the conversion executable from a pinned custom tools version. Define explicit inputs, structured results, cancellation, and timeouts.
3. Add ControlZebra project settings and a backend worker that holds one running capture and the latest pending save, if the scope interview confirms that policy.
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
