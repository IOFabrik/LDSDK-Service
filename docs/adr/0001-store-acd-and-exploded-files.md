# Store the ACD and exploded files in each automatic revision

Context: Historical decision for the [automatic capture design](../automatic-capture.md). The current [implementation phases](../implementation-phases.md) separate explicit conversion from Save Changes; this decision does not require automatic revisions in those phases.

Each automatic revision contains the captured ACD and its exploded project files. It excludes a complete L5X file and unrelated repository changes. The engineer chose exploded files as the generated representation and deferred changes to the existing viewer to a separate issue.
