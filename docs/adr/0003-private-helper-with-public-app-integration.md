# Keep the helper private and app integration public

Keep conversion and explosion source private and closed, and place the capture worker and UI integration in ControlZebra's public app repository. This preserves the existing app build and Git ownership without private app components. Include the compiled helper in the normal Windows installer, with third-party licenses and notices preserved.
