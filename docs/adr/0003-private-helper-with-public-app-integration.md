# Original decision to keep the helper private

**Superseded.** IOFabrik now publishes the helper source. The [license grant](../../README.md#license) covers IOFabrik-owned material under AGPL-3.0-or-later. Third-party licenses and SDK redistribution terms remain separate.

The [automatic capture design](../automatic-capture.md) originally kept the conversion code private and the app integration public. It proposed bundling the compiled helper with the Windows installer and preserving third-party notices.

The [division of responsibilities](0002-iofabrik-owns-capture-and-git.md) still applies. The helper converts projects, and the desktop app handles Git and the user interface.
