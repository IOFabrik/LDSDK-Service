# LDSDK Service

Design for automatic Studio 5000 project capture in [IOFabrik](https://github.com/IOFabrik/IOFabrik-CE).

When an engineer saves an ACD project, IOFabrik should export and explode that saved version, then create a revision containing the ACD and its generated files.

This repository is private. Its original implementation is closed source. The scope is confirmed, and the repository currently contains design documents only. It has no executable or SDK binaries.

- [Final automatic capture plan](docs/automatic-capture.md)
- [Glossary](GLOSSARY.md)
- [Decision to store ACD and exploded files](docs/adr/0001-store-acd-and-exploded-files.md)
- [Decision that IOFabrik owns capture and Git](docs/adr/0002-iofabrik-owns-capture-and-git.md)
- [Decision to keep the helper private and app integration public](docs/adr/0003-private-helper-with-public-app-integration.md)

The design draws on the [IOFabrik fork of Rockwell's custom tools](https://github.com/IOFabrik/ra-logix-designer-vcs-custom-tools). No MIT or other open source license is granted for this repository's original implementation. Reused third-party source retains its own license and notices. SDK binary redistribution requires separate verification before packaging.

The capture worker and UI integration belong in the public IOFabrik app repository. The helper source stays private, and its compiled executable ships in the normal Windows installer.
