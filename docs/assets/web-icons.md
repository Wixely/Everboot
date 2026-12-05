# Web icons

Verified: 2026-12-02. The web icons reuse the existing `everboot-logo-retro.png` shown in
the repository README. Public source:
<https://github.com/Wixely/Everboot/blob/main/docs/assets/everboot-logo-retro.png>.
The public and local source SHA-256 is
`06c318895dd765e561f2f82e8866f5c079adc7190d3ed095a29bbbdb589dd5bf`.

`src/Everboot/wwwroot/` contains transparent PNG derivatives at 64 pixels (`favicon.png`),
180 pixels (`apple-touch-icon.png`) and 512 pixels (`app-icon.png`). They were resized with
Windows System.Drawing using high-quality bicubic interpolation, preserving aspect ratio
and transparency. The artwork is unchanged and served locally with the application.

To update, replace the canonical logo deliberately, regenerate these three sizes, and verify
the icon declarations and responses from a published application.
