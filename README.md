# LDSDK Service

Private manual Studio 5000 conversion helper and designs for [IOFabrik](https://github.com/IOFabrik/IOFabrik-CE).

Phase 1 provides filename eligibility and a dummy **Generate preview** action in both file-browser layouts. It starts no SDK process and generates no files. Later phases plan explicit conversion, representation-aware saves, verified merges, and recovery management.

This repository is private. Its original implementation is closed source. The first manual-generation implementation slice provides a noninteractive Windows x64 copy/export/explode helper, SDK-free behavioral tests and a Windows SDK smoke-test script. It does not publish generated files, wire the app menu or ship an installer. The [implementation phases](docs/implementation-phases.md) describe release requirements, not completed releases.

Protocol v3 returns a schema-2 Ed25519-signed source/output manifest. Signing runs only after the captured source and generated files are validated. The product signing key is supplied securely at build time; unsigned helper builds are refused. The app verifies offline using public keys.

See [building and testing the helper](docs/helper-development.md). The public protocol and app-side validator belong to the IOFabrik app repository. The helper uses vendor revision `923a9675a53637515c8a5088ff7eed41a9b3eb82` and exact SDK client version `2.1.974`; tested compatibility is recorded separately from release support.

- [Implementation phases](docs/implementation-phases.md)
- [Manual conversion and merge design](docs/manual-conversion-and-merge.md)
- [SDK concurrency limits and Windows validation](docs/sdk-concurrency.md)
- [Glossary](GLOSSARY.md)
- [Historical automatic capture plan](docs/automatic-capture.md)
- [Historical decision to store ACD and exploded files in automatic revisions](docs/adr/0001-store-acd-and-exploded-files.md)
- [Decision that IOFabrik owns capture and Git](docs/adr/0002-iofabrik-owns-capture-and-git.md)
- [Decision to keep the helper private and app integration public](docs/adr/0003-private-helper-with-public-app-integration.md)

The design draws on the [IOFabrik fork of Rockwell's custom tools](https://github.com/IOFabrik/ra-logix-designer-vcs-custom-tools). No MIT or other open source license is granted for this repository's original implementation. Reused third-party source retains its own license and notices. SDK binary redistribution requires separate verification before packaging.

App orchestration, UI, Git integration, the public protocol contract, and installer integration belong in the public IOFabrik app repository. The helper source stays private. The first SDK release plans to include its compiled executable in the normal Windows installer after packaging and redistribution checks pass. Phase 1 needs no SDK or helper payload.
