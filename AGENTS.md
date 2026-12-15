# Working on ZedSnap

These instructions apply throughout the repository. Run commands from the
repository root. Follow [Conventional Commits](CONTRIBUTING.md#commit-messages)
and keep every commit message line within 72 columns. Use a terse,
single-line subject with no body unless the user requests more detail.

## Where changes belong

- `src/ZedSnap/` contains the offline Windows application. Keep the production
  build compatible with x86 .NET Framework 4 on Windows 7 SP1 through Windows
  11, including WoW64. It ships without a Rust DLL or extra runtime packages.
- `src/ZedSnapMac/` contains the native Swift, AppKit, and ScreenCaptureKit
  application for macOS 14+. Keep OS permissions, windowing, input, and
  clipboard handling in the platform code.
- `core/` contains the Rust mosaic renderer and scroll overlap matcher. macOS
  links the static library. Windows uses the DLL in parity tests only. Read
  [the core guide](core/README.md) and [C header](core/include/zedsnap.h)
  before changing pixel layout, ownership, or the C interface.
- `src/ZedSnap/Resources/Strings*.resx` supplies English, Simplified Chinese,
  Traditional Chinese, and Japanese strings to both platforms. Preserve
  fallback behavior. The Windows toolbar drawing code and `Tray.ico` are the
  visual references for the Mac toolbar and app icons. Keep
  [attribution](THIRD_PARTY_NOTICES.md) with the artwork.
- Keep setup, usage, and the public [integration contract](README.md#integration-contract)
  in the README. Update the four guides under `runtime-docs/` when Windows
  usage changes. The portable ZIP includes those guides.

## Behavior to preserve

- Keep the documented arguments, exit codes, and clipboard side effects
  compatible with embedding apps. Test copy, cancellation, save-only, and
  forwarding separately. OCR output must create a new PNG, never replace an
  existing file, and leave the clipboard unchanged. The host owns cleanup.
- Start new regions in Select mode. Check movement at desktop bounds, replacement
  selections, and resizing with an annotation tool active. Windows uses an
  8-pixel hit area on each side of the border. Check cursor feedback, tool
  retention, and preservation of annotations and per-mark mosaic settings.
- Pinning preserves the clipboard. Pins initially fit within 60% of the
  available screen and export full-resolution pixels at every zoom level.
  On Windows, check Ktalk monitor placement and original pixel size without
  DPI enlargement. Close All must affect only ZedSnap pins.
- Saving successfully ends a capture. Cancelling or failing to save keeps it
  open. For scrolling, reject ambiguous overlaps without advancing the last
  accepted frame. Enforce 24 million pixels, 30,000 rows, and 512 segments.

## Windows verification and packaging

Run the full suite in Windows PowerShell on an interactive desktop.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\test.ps1
```

The suite builds and self-tests the executable. It covers localization,
selection, IME, mosaic, pins, adaptive scrolling, pixel-exact stitching,
ambiguity and limit checks, scrollbar targeting, and pointer parking.
Use `-Fixture` or `-DesktopFixture` on `tests\screenshot-scroll.test.ps1`
to build interactive fixtures. For Rust changes, also run the
[Windows x86 comparison](core/README.md) with the MSVC toolchain.

`build.ps1` writes a standalone `zedsnap.exe` with embedded English,
Simplified Chinese, Traditional Chinese, and Japanese resources in
`artifacts\runtime`. Preserve that layout.

```powershell
python packaging/build_package.py
```

The packager builds from source, compares the extracted files with the build,
and runs the extracted executable's self-test. It writes
`ZedSnap-windows-x86-standalone-YYYYMMDD.zip` and its `.sha256` checksum to
`packaging\dist`. Use `--release-id YYYYMMDD-2` for another same-day build.

## macOS verification and signing

Use Xcode Command Line Tools and stable Rust. Cargo builds offline with the
lockfile. Run both scripts when changing the Mac app or shared core.

```sh
./test-macos.sh
./build-macos.sh
```

The tests use synthetic input for selection, annotation, stitching, and export.
The build targets the host architecture, verifies the signature, and runs
the bundled self-test before replacing `artifacts/macos/ZedSnap.app`.
Check live screen recording, shortcuts, IME, multiple displays, scrolling
targets, Excel, and host integrations separately when affected. Report which
checks ran and which still need an interactive session.

For stable local signing, store only the 40-character certificate fingerprint
from `security find-identity -p codesigning` in
`~/Library/Application Support/ZedSnap/signing-identity`. Keep the private key
in the login Keychain. `ZEDSNAP_SIGN_IDENTITY` overrides the file. An explicit
`-` or no configured identity selects ad-hoc signing. Never silently fall
back to ad-hoc signing if a configured identity fails. Changing identities
can invalidate existing screen recording grants.

## Continuous integration

[The dev-macos workflow](.github/workflows/dev-macos.yml) runs on pushes to
`dev-macos` and manual dispatch. Windows runs localization, scrolling, x86
Rust tests, C# pixel comparison, and the executable self-test. macOS runs
both scripts above and packages the app. Check the job results and artifacts
for the intended commit. A passing workflow leaves the full interactive
Windows suite and live Mac checks unverified.
