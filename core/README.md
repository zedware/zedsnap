# Experimental shared core

The first operation renders mosaic blocks from an opaque, top-down BGRA8
desktop into a separate, initialized canvas. Both buffers include row padding
and must hold at least `stride * height` bytes. Coordinates are image pixels.
See [the C interface](include/zedsnap.h) for the calling contract.

Run from the repository root on macOS with stable Rust and the Xcode Command
Line Tools installed.

```sh
./test-macos.sh
```

This runs the Rust equivalents of the Windows mosaic cases and links a Swift
smoke test against the static library. It requires no screen permissions.

For a direct pixel comparison on Windows, install stable Rust with the MSVC
toolchain and Visual Studio C++ x86 build tools. Run in Windows PowerShell.

```powershell
rustup target add i686-pc-windows-msvc
powershell -NoProfile -ExecutionPolicy Bypass -File .\tests\mosaic-bridge.ps1
```

The comparison builds the original Windows application and a separate x86
test executable. Only the test loads the Rust DLL. The production Windows
build and package still use C# alone. This experiment does not establish
Windows 7 compatibility for the Rust DLL.

The macOS build statically links the mosaic and vertical overlap functions.
The overlap function samples 64 BGRA pixels per row, tries an exact
suffix-prefix match, then checks approximate matches for ambiguity. Callers
retain the last accepted frame, append only new rows and enforce total output
limits. The current Windows runtime keeps its original stitcher.
