# Keep the helper private and app integration public

Context: Recorded for the [historical automatic capture design](../automatic-capture.md). The source boundary also applies to the current [implementation phases](../implementation-phases.md). Helper packaging belongs to a later SDK release; Phase 1 requires no helper payload.

Keep conversion and explosion source private and closed, and place the capture worker and UI integration in IOFabrik's public app repository. This preserves the existing app build and Git ownership without private app components. Include the compiled helper in the normal Windows installer, with third-party licenses and notices preserved.
