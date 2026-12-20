# Store the ACD and exploded files in each automatic revision

Context: Historical decision for the [automatic capture design](../automatic-capture.md). The later [implementation plan](../implementation-phases.md) separated explicit conversion from Save Changes and did not require automatic revisions.

Each automatic revision contains the captured ACD and its exploded project files. It excludes a complete L5X file and unrelated repository changes. The engineer chose exploded files as the generated representation and deferred changes to the existing viewer to a separate issue.
