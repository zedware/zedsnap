#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
app=artifacts/macos/ZedSnap.app
mkdir -p "$app/Contents/MacOS"
cp src/ZedSnapMac/Info.plist "$app/Contents/"
swiftc -O -target "$(uname -m)-apple-macosx14.0" -module-cache-path artifacts/macos/ModuleCache \
    src/ZedSnapMac/*.swift -o "$app/Contents/MacOS/ZedSnap"
codesign --force --sign - "$app"
codesign --verify --strict "$app"
