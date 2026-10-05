# LDSDK Service

Design for automatic Studio 5000 project capture in [ControlZebra](https://github.com/ControlZebra/controlzebra-oss).

When an engineer saves an ACD project, ControlZebra should export and explode that saved version, then create a revision containing the ACD and its generated files.

The scope interview is in progress. This repository contains design documents only. It has no executable or SDK binaries.

- [Automatic capture design](docs/automatic-capture.md)
- [Glossary](GLOSSARY.md)
- [Decision to store ACD and exploded files](docs/adr/0001-store-acd-and-exploded-files.md)
- [Decision that ControlZebra owns capture and Git](docs/adr/0002-controlzebra-owns-capture-and-git.md)

The design draws on the [ControlZebra fork of Rockwell's custom tools](https://github.com/ControlZebra/ra-logix-designer-vcs-custom-tools). Source licensing and SDK redistribution are separate questions. A license for this repository has not yet been selected.
