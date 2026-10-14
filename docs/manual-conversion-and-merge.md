# Manual Studio 5000 conversion and managed merges

Status: Current design boundaries for the [implementation phases](implementation-phases.md). Real conversion and managed merge capabilities are planned work, not claims about the installed app. The [older automatic capture design](automatic-capture.md) is historical.

## Phase 1: Filename-only Generate preview

In both grid and list file-browser layouts, right-clicking any file shows **Generate preview**. Compute eligibility from that file's basename when opening its context menu: a nonempty stem, exactly one dot, and a case-insensitive ACD extension. Enable the item for eligible filenames and grey it out for all others.

- Accept `Controller.ACD`, `Controller.acd`, and `Controller.AcD`.
- Reject `Controller.BAK042.ACD`, `Controller.something.acd`, `Controller.acd.something`, `Controller.txt`, `Controller`, and `.ACD`.
- Dots in parent directory names do not count. `folder.with.dots/Controller.ACD` remains eligible.
- Tracked and Git-ignored files with an eligible basename have the same enabled item.

The enabled action remains a dummy in Phase 1. Clicking it starts no SDK process and creates no preview or other generated files. It does not enable automatic monitoring. Filename eligibility gives no assurance that a file is a valid, readable, supported, or otherwise eligible input for real conversion.

Phase 1 does not check effective Git-ignore rules, explain a rule or its source, or preview/apply Rockwell ignore rules. The earlier ignore workflow is deferred without assigning it to a new phase. The required installed release gate is Windows x64 in both browser layouts, with build identity, filename and state checks, and evidence of no SDK activity or generated files. The [Phase 1 gate](implementation-phases.md#installed-release-gate) and [verification issue](https://github.com/IOFabrik/IOFabrik-CE/issues/100) define the remaining evidence and release requirements.

## Real conversion eligibility

The Phase 1 filename result is only a menu filter. Before later real conversion, specify and implement checks for the requested source's saved contents, effective ignore rules, repository/worktree identity, managed output ownership, compatible prerequisites, and publication conditions. Recheck the applicable conditions before publishing; an earlier enabled menu item does not authorize publication after the source or repository changes.

The helper's supported inputs and SDK/Studio combinations still need to be selected and verified. A simple ACD filename does not select versions or prove compatibility. The deferred rule/source feedback and Rockwell ignore preview/apply workflow is not a prerequisite already delivered by Phase 1, and this document assigns it no implementation phase.

Live conversion eligibility and historical committed merge-input preparation are distinct checks. Phase 3 must prepare actual committed inputs, including LFS content and historical ACDs excluded by current ignore rules. Settle the historical-input policy for that work rather than rejecting or accepting a committed input solely from its current menu state.

## Manual conversion and Save Changes

Phase 2 introduces explicit conversion of a saved ACD. It gives each managed ACD a stable identity and separate output with tracked ownership settings, including several ACDs or identical filenames in different directories. Obtain a consistent private copy and preserve the source bytes. Validate complete exploded output and pairing metadata before publication.

Conversion publishes validated output without changing the working ACD or creating a revision. Retain local evidence relating that output to the saved version and detect later ACD saves as outdated output. An association with a managed identity alone does not prove a match.

Save Changes includes matching generated additions and deletions with the chosen ACD at the shared backend commit boundary, including Save to new branch and initial saves. Allow newer or unverified ACD saves while omitting mismatched unpublished output. Preserve unrelated staging and newer working contents. Coordinate save, branch, discard, Undo, replay, and abort with publication and pending operations.

Save Changes, reopening a repository, and Undo Last Save start no conversion. Real conversion requires an explicit engineer request. Phase 1's Generate preview dummy must not be described as already providing that workflow.

## Managed merge preparation and completion

Phase 2 gates backend paths that could merge managed ACDs until Phase 3 provides verified preparation and completion. Cover Update, ordinary and selective Merge, Sync's pull, startup pull, and final-conflict completion. Fetching and sharing completed revisions remain available when no managed integration is required; unmanaged merges retain their existing workflow.

Phase 3 fixes current, incoming, and base revisions and prepares their verified representations in a private worktree. **Convert merge inputs** explicitly requests missing or outdated extraction. The resolver uses the private index, preserves rename relationships and unrelated conflicts, and handles ACDs and pairing metadata through the managed-pair workflow.

Resolving text conflicts does not automatically complete a managed merge. **Complete merge** is available only when every resolved project has an existing ACD that matches its complete representation under the accepted validation policy. Confirm closure of affected Studio projects, preserve durable publication backups, publish validated files to the live project, and create the local merge commit there with the original parents. Respect configured hooks and signing; retain hook edits that invalidate validated content and require revalidation. Sync shares the completed revision.

If a resolved project needs a new ACD, Phase 3 retains the private resolution and recovery work without publishing a partial merge. Phase 4 adds **Build ACD and complete merge**, with reconstruction, SDK conversion, re-export, and complete round-trip validation before using the same completion path. Keep resolved input fixed; changes invalidate the old completion evidence.

## Recovery and reconnection

Persistent operation records, cancellation recovery, explicit Retry and discard, retention, and storage admission belong in the first SDK release. They are required before any conversion release, rather than postponed until Phase 5. Retain recoverable source copies, resolutions, publication backups, and uncertain SDK activity. Reconcile actual commit outcomes after interruption before attempting another commit.

Missing or moved sources retain their managed identity, output, and recovery work. Phase 5 adds explicit reconnection and a consolidated operation/storage view. Reconnection preserves output history, rechecks eligibility, ownership, and pair evidence, and starts no automatic conversion. Matching names or bytes are not a substitute for explicit identity association.

## Decisions and repository ownership

Q21 (generated bytes and Git rewriting), Q22 (histories with multiple merge bases), Q23 (machine-wide SDK scheduling), and supported SDK/Studio versions remain deferred and undecided. Recommendations remain proposals. Resolve them before implementing the later work that uses them, as mapped in [the implementation plan](implementation-phases.md#deferred-decisions-for-later-work). They do not block Phase 1 and this design selects no version values.

Before SDK implementation, specify the public contract, format/dependency pins, validation policy, operation record schemas, cleanup criteria, and runtime/client packaging. Verify supported combinations and redistribution terms before shipping. Q9's handling of unrelated working changes and staging remains tentative for Phase 3. Q10's live publication followed by a local merge commit is accepted.

App UI, orchestration, Git integration, the public protocol schema, and installer integration belong in [IOFabrik-CE](https://github.com/IOFabrik/IOFabrik-CE). Extraction, reconstruction, validation, and SDK adapter implementation belong in private [LDSDK-Service](https://github.com/IOFabrik/LDSDK-Service). Later SDK releases ship compatible app/helper builds together through managed tools, with verified artifacts, offline installation, and third-party notices. Phase 1 requires no helper or SDK payload.
