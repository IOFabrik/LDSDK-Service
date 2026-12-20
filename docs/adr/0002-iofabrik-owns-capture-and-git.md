# IOFabrik owns capture and Git

Context: Recorded for the [historical automatic capture design](../automatic-capture.md). The later [manual conversion design](../manual-conversion-and-merge.md) kept the same responsibilities for orchestration and Git without introducing automatic capture.

The executable performs conversion and explosion only. IOFabrik owns project selection, capture scheduling, and Git operations. This keeps automatic revisions within the same branch and repository coordination model as the existing app instead of introducing an independent service that also writes Git state.
