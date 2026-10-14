# LDSDK Service

Design for manual Studio 5000 project conversion and managed merges in [IOFabrik](https://github.com/IOFabrik/IOFabrik-CE).

Phase 1 provides filename eligibility and a dummy **Generate preview** action in both file-browser layouts. It starts no SDK process and generates no files. Later phases plan explicit conversion, representation-aware saves, verified merges, and recovery management.

This repository is private. Its original implementation is closed source. It currently contains design documents and ACD examples, with no executable or SDK binaries. The [implementation phases](docs/implementation-phases.md) describe release requirements, not completed releases; Phase 1 still requires installed Windows x64 verification. Conversion policies and supported SDK/Studio versions remain undecided.

- [Implementation phases](docs/implementation-phases.md)
- [Manual conversion and merge design](docs/manual-conversion-and-merge.md)
- [Glossary](GLOSSARY.md)
- [Historical automatic capture plan](docs/automatic-capture.md)
- [Historical decision to store ACD and exploded files in automatic revisions](docs/adr/0001-store-acd-and-exploded-files.md)
- [Decision that IOFabrik owns capture and Git](docs/adr/0002-iofabrik-owns-capture-and-git.md)
- [Decision to keep the helper private and app integration public](docs/adr/0003-private-helper-with-public-app-integration.md)

The design draws on the [IOFabrik fork of Rockwell's custom tools](https://github.com/IOFabrik/ra-logix-designer-vcs-custom-tools). No MIT or other open source license is granted for this repository's original implementation. Reused third-party source retains its own license and notices. SDK binary redistribution requires separate verification before packaging.

App orchestration, UI, Git integration, the public protocol schema, and installer integration belong in the public IOFabrik app repository. The helper source stays private. The first SDK release plans to include its compiled executable in the normal Windows installer after packaging and redistribution checks pass. Phase 1 needs no SDK or helper payload.
