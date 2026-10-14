# Studio 5000 conversion and managed merges

IOFabrik's current design covers explicit conversion of saved ACD projects and verified managed merges. The [implementation phases](docs/implementation-phases.md) distinguish the Phase 1 preview placeholder from later real conversion.

## Language

**Preview filename eligibility**:
A filename classification: the file's basename has a nonempty stem, exactly one dot, and an ACD extension without regard to letter case. Parent directory names, tracking, and Git-ignore status are outside this classification.

**Generate preview**:
The file-browser action associated with an ACD preview. Its Phase 1 form is a placeholder, not a generated preview.

**Conversion eligibility**:
The conditions a saved ACD must satisfy for a requested real conversion. Filename eligibility alone does not establish conversion eligibility.

**ACD project file**:
The binary Studio 5000 project file that the engineer saves while working in Studio 5000.

**Saved version**:
The contents of an ACD project file after Studio 5000 finishes a save. Unsaved changes in Studio 5000 are outside that version.

**Exploded project files**:
The XML and text files produced by decomposing an L5X export into its project components.

**Managed ACD**:
An ACD associated with a stable project identity and its own generated output. The identity can survive a missing or moved source.

**Pair evidence**:
Evidence that a particular saved ACD and its complete exploded representation match. A shared managed identity alone does not establish that match.

**Conversion helper**:
The executable that converts saved ACD projects and their representations at IOFabrik's request.

**Selected branch**:
The branch currently selected for the open project in IOFabrik.

## Historical automatic capture language

These terms belong to the [older automatic capture design](docs/automatic-capture.md), not the current implementation phases.

**Monitored project**:
The project open in IOFabrik for which the engineer enabled automatic capture in the earlier design.

**Capture**:
An ACD saved version and the exploded project files produced from that same version.

**Automatic revision**:
A revision that IOFabrik creates from a completed capture on the engineer's selected branch.

**Running capture**:
The saved version that IOFabrik is currently processing into an automatic revision.

**Pending capture**:
A saved version awaiting processing or recovery after a failed capture. Multiple pending saves combine into the latest saved version.

**Paused capture**:
Capture that requires an engineer's action before it can continue. Reopening a project does not clear an explicit pause.

**Authoritative project**:
The selected ACD that defines the project contents. Its exploded files describe that saved version rather than acting as a separate editable source.
