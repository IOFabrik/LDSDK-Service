# IOFabrik owns capture and Git

Context: Recorded for the [historical automatic capture design](../automatic-capture.md). The same app/helper ownership boundary applies to orchestration and Git in the current [manual conversion design](../manual-conversion-and-merge.md); it does not introduce automatic capture into those phases.

The executable performs conversion and explosion only. IOFabrik owns project selection, capture scheduling, and Git operations. This keeps automatic revisions within the same branch and repository coordination model as the existing app instead of introducing an independent service that also writes Git state.
