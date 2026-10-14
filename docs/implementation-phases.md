# LDSDK implementation phases

Status: Design aligned with [Phase 1](https://github.com/IOFabrik/LDSDK-Service/issues/1) and its [documentation child](https://github.com/IOFabrik/LDSDK-Service/issues/6). Each phase tracks a complete installed release. This plan does not assert that a release gate has passed.

The [manual conversion and merge design](manual-conversion-and-merge.md) defines the workflow boundaries. The earlier [automatic capture plan](automatic-capture.md) is historical and does not define these phases.

## Phase 1: Filename eligibility and preview placeholder

The installed Windows x64 app shows **Generate preview** when an engineer right-clicks any file in either the grid or list file-browser layout. The item is enabled only when the file's basename has a nonempty stem, exactly one dot, and an ACD extension matched without regard to letter case. It is greyed out for other filenames.

| Filename | Phase 1 action |
| --- | --- |
| `Controller.ACD` | Enabled dummy |
| `Controller.acd` | Enabled dummy |
| `Controller.AcD` | Enabled dummy |
| `Controller.BAK042.ACD` | Disabled |
| `Controller.something.acd` | Disabled |
| `Controller.acd.something` | Disabled |
| `Controller.txt` | Disabled |
| `Controller` | Disabled |
| `.ACD` | Disabled |

Dots in parent directory names do not affect the result: `folder.with.dots/Controller.ACD` is eligible. Tracking and Git-ignore status do not affect it either. Compute the filename result when opening the context menu, including after switching files or layouts.

The enabled action is a dummy. Clicking it starts no SDK process, creates no preview or other generated files, and starts no automatic monitoring. A filename result does not establish eligibility for future real conversion.

Phase 1 delivers no effective Git-ignore checking, rule/source explanation, or Rockwell ignore preview/apply workflow. That earlier ignore workflow is deferred without an assigned implementation phase. Later conversion work must supply the checks it requires rather than assuming Phase 1 delivered them.

App implementation and installed verification belong in [IOFabrik-CE](https://github.com/IOFabrik/IOFabrik-CE); design-document alignment belongs here. The release has no SDK/helper dependency. Q21, Q22, Q23, and supported SDK/Studio version decisions do not block this placeholder.

### Installed release gate

- Complete the [app implementation child](https://github.com/IOFabrik/IOFabrik-CE/issues/99) and [design-document child](https://github.com/IOFabrik/LDSDK-Service/issues/6).
- Record the installed Windows x64 app's build identity and test both browser layouts against every filename above, including switching files and reopening menus.
- Test an eligible basename under a directory with dots, and both tracked and Git-ignored eligible files.
- Verify enabled and disabled states, and that clicking the dummy starts no SDK process and creates no generated files. Existing file-browser actions must continue to work.
- Attach reproducible results and screenshots to the [installed verification child](https://github.com/IOFabrik/IOFabrik-CE/issues/100). Make the app release available, run normal available automated checks for other platforms, and describe filename-only eligibility and the placeholder's limits in documentation and release notes.

Close the Phase 1 umbrella only when this installed Windows x64 gate passes. No SDK installation or supported-version selection is required for that gate.

## Phase 2: Manual conversion and representation-aware saves

[Phase 2](https://github.com/IOFabrik/LDSDK-Service/issues/2) depends on Phase 1. It introduces real conversion only after an explicit engineer request, a compatible private helper, validated exploded output, stable managed identities, and representation-aware Save Changes. Extraction preserves the source ACD and creates no revision; Save Changes records the appropriate pair later and preserves unrelated staging and newer working contents.

This phase must implement and recheck real conversion eligibility, repository identity, output ownership, and publication conditions. Phase 1 supplies only the filename result. It supplies neither effective Git-ignore validation nor ignore setup; the deferred ignore workflow has no assigned phase. Define the required handling of effective ignore rules before real conversion, and test changed rules. Historical merge inputs require their own validation in Phase 3.

Specify the public contract, format and dependency pins, validation policy, operation records, SDK cleanup criteria, and runtime/client packaging before SDK implementation. Decide the applicable deferred policies below. Verify tested SDK/Studio combinations and redistribution terms before shipping the app and helper together.

Recovery, explicit Retry and discard, cancellation, retention, storage admission, and merge gates are part of this first SDK release. Save Changes, repository reopening, and Undo Last Save must start no conversion. Preserve missing or moved sources' identities, output, and retained work; explicit reconnection is reserved for Phase 5. Use the Phase 2 issue's installed Windows failure checks and closure checklist for its release gate.

## Phase 3: Verified merges using existing matching ACDs

[Phase 3](https://github.com/IOFabrik/LDSDK-Service/issues/3) depends on Phase 2 extraction and validation records. Prepare fixed committed current, incoming, and base revisions in a private worktree, including actual Git LFS bytes. Convert merge inputs only after an explicit request when evidence is missing or outdated. Preserve rename relationships and unrelated conflicts.

Historical committed ACDs excluded by current ignore rules remain a required test case. Use the selected historical-input policy rather than assuming the current filename result or an unimplemented Phase 1 ignore workflow proves eligibility.

Complete a managed merge only on explicit request and only when every resolved project has an existing verified matching ACD. Publish the validated files, then create the local merge commit with the captured original parents, respecting hooks and signing. Route managed integrations from Update, Merge, and Sync through this workflow; startup pull starts no conversion. If a new ACD build is required, retain the private resolution without publishing a partial merge.

Q9, treatment of unrelated working changes and staging, remains tentative and must be settled before this phase's implementation. Q10's live publication followed by a local merge commit is accepted. Decide the applicable deferred policies below, and use the Phase 3 issue's installed merge and recovery checks for the release gate.

## Phase 4: Validated ACD builds and full managed merge completion

[Phase 4](https://github.com/IOFabrik/LDSDK-Service/issues/4) depends on Phase 3. Add **Build ACD and complete merge**: reconstruct private L5X, build a private ACD, re-export it, and validate the complete represented project against the fixed resolved input. A successful process exit or nonempty ACD alone does not prove a match.

Version and pin compatible app/helper contracts. Reuse Phase 3 publication, hooks, signing, local commit, and recovery only when every required pair is valid. A later resolution change invalidates completion evidence. Stop a batch at its first failure and retain still-verifiable successes for explicit retry. Prove round-trip behavior for every declared capability and selected SDK/Studio combination before enabling the action. Use the Phase 4 issue's installed round-trip and failure checks for the release gate.

## Phase 5: Explicit reconnection and recovery management

[Phase 5](https://github.com/IOFabrik/LDSDK-Service/issues/5) depends on Phase 4. Add explicit reconnection of a moved or renamed ACD to its existing managed identity, preserving output history. Recheck conversion eligibility and ownership; names or matching bytes do not establish identity or prove that the representation matches. Reconnection starts no conversion.

Add a consolidated view of retained operations and storage with state-appropriate Retry, recovery, and discard. Preserve pending publication backups, uncertain SDK activity, active requests, and existing revisions. Basic recovery and storage admission already belong in Phases 2 through 4. Use the Phase 5 issue's installed reconnection and recovery checks for the release gate.

## Deferred decisions for later work

These decisions remain undecided. Any recommendations are proposals, not adopted policy. Resolve each before implementing the later work that uses it; none blocks Phase 1.

| Decision | Later work that requires it |
| --- | --- |
| Q21: Generated bytes and Git rewriting | Real conversion publication, pair validation, representation-aware saves, and managed merge publication |
| Q22: Histories with multiple merge bases | Managed merge preparation and completion |
| Q23: Machine-wide SDK scheduling mechanism | SDK extraction and builds, cancellation, and recovery from uncertain vendor activity |
| Supported SDK and Studio versions | Helper/API and runtime compatibility, tested conversion and round-trip capabilities, and installed SDK releases |

No SDK or Studio version values are selected here. The earlier automatic capture plan's version targets do not settle this decision. Effective Git-ignore checking, rule/source feedback, and Rockwell ignore preview/apply remain deferred work without a selected implementation phase.
