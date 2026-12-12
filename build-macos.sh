#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
app=artifacts/macos/ZedSnap.app
mkdir -p "$app/Contents/MacOS"
cp src/ZedSnapMac/Info.plist "$app/Contents/"
export CARGO_TARGET_DIR="$PWD/artifacts/macos/core"
export MACOSX_DEPLOYMENT_TARGET=14.0
cargo build --release --locked --offline --manifest-path core/Cargo.toml
mkdir -p "$app/Contents/Resources"
cp src/ZedSnap/Resources/*.resx "$app/Contents/Resources/"
swiftc -O -import-objc-header core/include/zedsnap.h "$CARGO_TARGET_DIR/release/libzedsnap_core.a" -target "$(uname -m)-apple-macosx14.0" -module-cache-path artifacts/macos/ModuleCache \
    src/ZedSnapMac/*.swift -o "$app/Contents/MacOS/ZedSnap"
codesign --force --sign - "$app"
codesign --verify --strict "$app"
"$app/Contents/MacOS/ZedSnap" --self-test
