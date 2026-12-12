# ZedSnap

ZedSnap is an offline screenshot tool for Windows and macOS. Capture a region,
annotate it, and copy, save, or pin the result above other windows. Scrolling
capture stitches a long document into one image.

## Get started

| | Windows | macOS development build |
| --- | --- | --- |
| Requirements | Windows 7 SP1 through Windows 11, .NET Framework 4 | macOS 14 or later |
| Capture a region | **F1** | **⌘⇧A** |
| Pin the clipboard image | **F3** | **⌘⇧P** |
| Undo the last mark | **Ctrl+Z** | **⌘Z** |
| Copy the selection | **Enter** | **Return** or **⌘C** |
| Cancel | **Esc** | **Esc** or right-click |

Development builds for both platforms are available as artifacts on
[GitHub Actions](https://github.com/zedware/zedsnap/actions?query=branch%3Adev-macos).
Open a successful run on `dev-macos` and download the artifact for your platform.

User guides · [English](runtime-docs/README.md) ·
[简体中文](runtime-docs/README.zh-CN.md) · [繁體中文](runtime-docs/README.zh-TW.md) ·
[日本語](runtime-docs/README.ja-JP.md)

### Windows

Extract the entire ZIP into one folder and run `zedsnap.exe`. Keep the language
folders beside the executable. Closing or minimizing the main window leaves
ZedSnap running. Double-click the **Z** in the notification area to reopen it,
or right-click and choose **Exit** to quit.

### macOS development build

Unzip the Mac package and open `ZedSnap.app`. The development build is
not notarized. When prompted, allow screen recording in **System Settings →
Privacy & Security → Screen & System Audio Recording**, then reopen the app.
Switching signing identities can require granting access again.

ZedSnap starts a capture on launch and stays in the menu bar. Use the **Z**
menu to capture again, change shortcuts or language, close pins, or quit.
A selection must fit on one display. No Rust installation is needed to run the app.

## Shortcuts and language

On either platform, use **Keyboard shortcuts…** to change the defaults and
**Language** to follow the system or select English, Simplified Chinese,
Traditional Chinese, or Japanese. ZedSnap remembers these settings.

## Capture and edit

1. Drag a rectangle and release to review it. In **Select** mode, drag inside
   to move it or draw outside to replace it and discard existing marks. Drag
   an edge or corner to resize while keeping your marks and active tool.
2. Choose a drawing tool to open its options. The shape button remembers
   your last rectangle, rounded rectangle, circle, or ellipse. Adjust the
   stroke for shapes, arrows, and pens. Pick a diameter for numbered steps.
   Each mosaic keeps its own block size and color or grayscale mode.
3. Use the checkmark to copy, the save button to write a file, or the pin to
   keep the image on screen. Cancelling a save leaves the selection open.

On Mac, drag the grip to move both toolbar rows. Use the sliders for extra
colors and sizes. Select **Watermark** to preview a tiled mark, then edit its
text, color, and size in the second row. Watermark settings are independent
of regular text. **Undo** removes the last annotation.

While editing text, press **Enter** or **Return** to finish editing. On Windows,
the label beside the editor shows the input language and keyboard or IME.
Press **Win+Space** to switch. On Mac, **Esc** discards the active text edit
and **⌘S** saves a PNG or JPEG when the editor is closed.

### Pinned images

Pinning leaves the clipboard unchanged. Drag a pin to move it, scroll to zoom,
or hover to reveal the red **×** in the upper-right corner. Right-click to copy, save, restore the
original size, or close one or all pins. Copy and save always use the original
resolution. You can keep pins open while taking another screenshot.

### Scrolling capture

Select the scrolling content, leaving out fixed headers, footers, and
scrollbars. Choose **Scrolling capture** before adding annotations. Review the preview
before copying or saving. If rows stop lining up, scroll back to the last
matched position and resume.

On Windows, press **Space**, then click inside the selection to start scrolling.
Press **Space** to pause, **Enter** to copy, or **Esc** to go back.
The [user guide](runtime-docs/README.md#capture-a-scrolling-window)
also covers capturing an entire Excel worksheet's used range.

On Mac, the blue outline marks the capture area. Scroll slowly by hand, or
allow **Accessibility** for automatic scrolling. Choose **Start scrolling**
and click inside the outline to choose the scrolling pane. ZedSnap intercepts
that click so it does not open a link. Keep the window in place.
If the pane starts at the bottom, ZedSnap tries scrolling upward after
three attempts without movement. **Shift-click** inside the outline to
start upward immediately. The image always reads from top to bottom.

Use **Space** to start or pause, **Return** to copy, or **Esc** to return to
selection while the controls have focus. A live thumbnail appears beside the
selection when space permits. Use **Preview** to inspect the stitched image.
**Back** returns to the scroll controls with your progress intact. **Save**
and the green checkmark also work directly from the controls. Existing
annotations are excluded from scrolling captures.

ZedSnap rejects uncertain joins and limits a stitched image to 24 million
pixels, 30,000 rows, and 512 accepted segments.

## Build from source

From the repository root, run the command for your platform.

**Windows PowerShell**

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
.\artifacts\runtime\zedsnap.exe
```

**macOS** requires Xcode Command Line Tools and stable Rust.

```sh
./build-macos.sh
open artifacts/macos/ZedSnap.app
```

## Integration contract

For one-shot capture, launch the executable directly and wait for it to exit.
Hosts manage their own shortcuts, window hiding, import, and fallback behavior.

```powershell
.\artifacts\runtime\zedsnap.exe --capture-mode=screenshot --delay=0
```

```sh
artifacts/macos/ZedSnap.app/Contents/MacOS/ZedSnap --capture-mode=screenshot --delay=0
```

| Option | Behavior |
| --- | --- |
| `--capture-mode=screenshot` | Show the toolbar after selection. Use `ocr` or `scroll` to start that action immediately. |
| `--delay=<milliseconds>` | Wait 0–10000 ms before capture. The one-shot default is 1500 ms. |
| `--locale=<culture>` | Choose the interface language, such as `zh-Hant` or `ja`. |
| `--watermark=<text>` | Set the initial watermark text. |
| `--ocr-output=<absolute PNG path>` | Enable [OCR handoff](#ocr-handoff). Required for OCR mode. |
| `--enable-forward` | Show the send button for the host's recipient picker. |
| `--route-targets` | Try Excel range export before falling back to region capture. |
| `--excel-export-only` | Report failure if Excel export fails. |
| `--tray` | Start in the notification area or menu bar without capturing. |

| Exit code | Host action |
| --- | --- |
| `0` | Import the new clipboard image. |
| `1` | No clipboard import. The user cancelled or saved to a file. |
| `3` | Read the OCR PNG and delete it after processing. |
| `4` | Use the copied image for forwarding and open the recipient picker. |
| Other | Handle failure. |

On Mac, Excel's Copy Picture command requires Automation permission. A single
selected cell requests the used range. Windows worksheet viewport automation
and Ktalk window ownership are unavailable on Mac. To pin an existing file on
Mac, use `--pin-image=/absolute/path.png` with optional `--pin-x` and `--pin-y`
in AppKit screen points. The caller retains the file. A one-shot pin keeps
the process alive until closed.

### OCR handoff

Pass a new, absolute PNG path. ZedSnap writes the rendered selection without
overwriting an existing file or changing the clipboard. The host performs OCR
and owns file cleanup. Without an output path the OCR button is disabled.
Omit `--route-targets` for manual selection. Ktalk enables this integration
on Windows 10 and 11 using its configured OCR engine.

## Contributing

See [Contributing](CONTRIBUTING.md) for commit conventions and
[AGENTS.md](AGENTS.md) for development, testing, signing, and packaging.

[Apache License 2.0](LICENSE) · [Third-party notices](THIRD_PARTY_NOTICES.md)
