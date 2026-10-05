# LDSDK Service

Design for automatic Studio 5000 project capture in [ControlZebra](https://github.com/ControlZebra/controlzebra-oss).

When an engineer saves an ACD project, ControlZebra should export and explode that saved version, then create a revision containing the ACD and its generated files.

This repository is private. Its original implementation is closed source. The scope interview is in progress, and the repository currently contains design documents only. It has no executable or SDK binaries.

- [Automatic capture design](docs/automatic-capture.md)
- [Glossary](GLOSSARY.md)
- [Decision to store ACD and exploded files](docs/adr/0001-store-acd-and-exploded-files.md)
- [Decision that ControlZebra owns capture and Git](docs/adr/0002-controlzebra-owns-capture-and-git.md)

The design draws on the [ControlZebra fork of Rockwell's custom tools](https://github.com/ControlZebra/ra-logix-designer-vcs-custom-tools). No MIT or other open source license is granted for this repository's original implementation. Reused third-party source retains its own license and notices. SDK binary redistribution requires separate verification before packaging.
