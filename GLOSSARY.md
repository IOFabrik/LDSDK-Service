# Automatic Studio 5000 capture

ControlZebra records saved Studio 5000 projects as revisions that engineers can review through the existing project timeline.

## Language

**Monitored project**:
The project currently open in ControlZebra for which the engineer has enabled automatic capture.

**ACD project file**:
The binary Studio 5000 project file that the engineer saves while working in Studio 5000.

**Saved version**:
The contents of an ACD project file after Studio 5000 finishes a save. Unsaved changes in Studio 5000 are outside that version.

**Exploded project files**:
The XML and text files produced by decomposing an L5X export into its project components.

**Capture**:
An ACD saved version and the exploded project files produced from that same version.

**Automatic revision**:
A revision that ControlZebra creates from a completed capture on the engineer's selected branch.

**Selected branch**:
The branch currently selected for the open project in ControlZebra.

**Running capture**:
The saved version that ControlZebra is currently processing into an automatic revision.

**Pending capture**:
A saved version awaiting processing or recovery after a failed capture. Multiple pending saves combine into the latest saved version.

**Conversion helper**:
The executable that exports an ACD saved version and produces its exploded project files at ControlZebra's request.

**Paused capture**:
Capture that requires an engineer's action before it can continue. Reopening a project does not clear an explicit pause.

**Authoritative project**:
The selected ACD that defines the project contents. Its exploded files describe that saved version rather than acting as a separate editable source.
