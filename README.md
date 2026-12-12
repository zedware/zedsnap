# ZedSnap

ZedSnap is a standalone Windows screenshot tool. It captures the virtual desktop,
supports region selection and annotation, copies the result to the clipboard, and
can stitch vertically scrolling content. Excel range export is used when available.

The application is intentionally offline and has no runtime package dependency. It
targets x86 .NET Framework 4 and Windows 7 SP1 through Windows 11. The x86 binary
also runs under WoW64 on 64-bit Windows.

The Mosaic tool offers Color (default) and Black & white (grayscale) modes beside
the block-size controls. Each drawn mosaic keeps its chosen mode.

Drag any selection edge or corner to resize the capture, including while an
annotation tool is active. The border has an 8-pixel hit area on either side and
shows the corresponding resize cursor. Resizing preserves annotations and the
active tool. New selections stay in Select mode: hover inside the region for the
four-way arrow cursor, then drag to move it within the desktop bounds. Choose an
annotation tool to draw; return to Select to move the region or choose a new one.

## Build

Run from Windows PowerShell:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

Outputs are written to `artifacts\runtime`:

- `zedsnap.exe`
- `zedsnap.exe.config`
- `zh\zedsnap.resources.dll`
- `zh-Hant\zedsnap.resources.dll`
- `ja\zedsnap.resources.dll`

Double-click `zedsnap.exe` to open the standalone window. Minimize or close it to keep ZedSnap in the notification area. Double-click the tray icon to reopen the window, or choose **Exit** from its menu.

While annotating text, the label beside the text box shows the active Windows input language, keyboard or IME, and the input mode when available. Press Win+Space to switch input methods.

Right-click the tray icon and choose **Language** to follow Windows or switch to English, Simplified Chinese, Traditional Chinese, or Japanese. The choice takes effect immediately and is remembered across launches.

Press **F1** to capture a region and **F3** to pin a clipboard image. Choose **Keyboard shortcuts…** to record your own shortcuts. Windows reserves each global shortcut for one application at a time. Changes are saved for your Windows user.

Use `--capture-mode=screenshot` for a one-shot capture. It waits 1.5 seconds by default so you can switch windows.
Use `--delay=<milliseconds>` to select a delay from 0 through 10000,
`--locale=<culture>` to choose UI resources, and `--watermark=<text>` to set the
initial watermark text. `--route-targets` enables Excel range routing before the
normal capture UI.

Click the pushpin button before Scroll to pin the selected screenshot, including
annotations, above other windows. Pins open centered on Ktalk's monitor when launched
from Ktalk, or the capture monitor when launched directly. They display at original
pixel size without Windows DPI enlargement; large images initially fit within 60% of
the available screen. Drag to move and use the mouse wheel to zoom. The close button
appears only while hovering over the image.

Right-click for Copy, Save as..., Close, Close all, and Restore original size.
Copy and Save as... use the full-resolution image, regardless of zoom. Closing all
targets ZedSnap pin windows only. Each pin is independent, so you can capture again
while pins remain open. Pinning itself does not change the clipboard.

Saving a normal or scrolling capture closes ZedSnap after the file is saved.
Cancelling the save dialog or a save failure leaves the capture open.

Exit code `0` means an image was copied to the clipboard, and `1` means the user
cancelled or saved to a file without copying. When launched with `--enable-forward`,
the toolbar also shows a send button. It copies the image and exits with code `4`
so the host application can open its recipient picker. Other values indicate failure.

## Portable package

From the repository root, run:

```powershell
python packaging/build_package.py
```

The script builds from source, extracts the ZIP, compares every packaged file
with the build, and runs the extracted executable's self-test. It writes
`ZedSnap-windows-x86-standalone-YYYYMMDD.zip` and its `.sha256` checksum to
`packaging\dist`. Use `--release-id YYYYMMDD-2` for another build on the same day.

Extract the entire ZIP into one folder and double-click `zedsnap.exe`. Keep
the language folders beside the executable.

## Test

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\test.ps1
```

The suite checks localization fallback, adaptive scrolling, pixel-exact stitching,
ambiguity rejection, capture limits, native scrollbar targeting and pointer
parking, then builds and self-tests the executable. Selection tests cover default
movement, toolbar tool switching, replacement selections, edge/corner resizing,
cursor feedback, annotation preservation, and desktop bounds. Interactive fixtures remain
available through switches on `tests\screenshot-scroll.test.ps1`.

## Integration contract

Hosts launch `zedsnap.exe` and consume the clipboard only after exit code `0`.
The supported arguments and exit codes above are the stable process boundary.
Hosts should retain their own shortcut, window-hiding, import, and fallback logic.

ZedSnap limits stitched images to 24 million pixels, 30,000 rows, and 512 accepted
segments. Uncertain joins are rejected instead of being silently merged.

See `THIRD_PARTY_NOTICES.md` for attribution of icon geometry.

## OCR handoff

An embedding app can pass `--ocr-output=<absolute PNG path>` to enable the OCR
action on the selection toolbar. The helper writes the rendered selection with
create-new semantics and exits with code 3. The caller owns file cleanup and OCR
processing. No clipboard image is written. Without this argument the OCR button
is disabled. Ktalk passes it only on Windows 10/11 and uses its configured OCR
engine. Code 0 remains clipboard capture; code 1 remains cancellation/save-only.

An embedding app can pass `--capture-mode=ocr` or `--capture-mode=scroll`
to start that action immediately after a new region is selected. The default
`--capture-mode=screenshot` leaves the selection toolbar open. OCR still
requires `--ocr-output`; omit `--route-targets` for manual OCR selection.

## macOS prototype (dev-macos)

On macOS 14 or later with Xcode Command Line Tools, run:

```sh
./build-macos.sh
open artifacts/macos/ZedSnap.app
```

Allow screen recording when prompted and reopen if needed. Drag on the display
containing the pointer at launch. Release to review the selection or drag
again to replace it. Click Copy, press Return or use Command-C to copy and exit.
Press Escape, right-click or click Cancel to exit without changing the clipboard.
This local ad-hoc signed build supports
one display per capture. Annotation, pins and scrolling remain Windows-only.

With stable Rust installed, run `./test-macos.sh` for selection geometry and
the [experimental mosaic engine](core/README.md). The capture app does not
yet use that engine. Pushes to `dev-macos` build both platforms on GitHub
Actions, compare Windows and Rust mosaic pixels and upload the Windows x86
runtime. Interactive desktop behavior still needs separate testing.
