#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"

# Store only a certificate fingerprint locally. Private keys stay in Keychain.
config="$HOME/Library/Application Support/ZedSnap/signing-identity"
identity=${ZEDSNAP_SIGN_IDENTITY:-}
if [[ -z "$identity" && -f "$config" ]]; then
    identity=$(cat "$config")
    if [[ ! "$identity" =~ ^[[:xdigit:]]{40}$ ]]; then
        echo "Invalid signing certificate fingerprint in $config" >&2
        exit 1
    fi
fi
identity=${identity:--}

export CARGO_TARGET_DIR="$PWD/artifacts/macos/core"
export MACOSX_DEPLOYMENT_TARGET=14.0
cargo build --release --locked --offline --manifest-path core/Cargo.toml

# Leave the installed build intact if compilation or signing fails.
stage=$(mktemp -d "$PWD/artifacts/macos/build.XXXXXXXX")
app="$stage/ZedSnap.app"
mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"
cp src/ZedSnapMac/Info.plist "$app/Contents/"
cp src/ZedSnap/Resources/*.resx "$app/Contents/Resources/"
# Windows uses Tray.ico for the executable, main window and status icon.
cp THIRD_PARTY_NOTICES.md "$app/Contents/Resources/"
icons="$stage/ZedSnap.iconset"
mkdir "$icons"
sips -s format png src/ZedSnap/Tray.ico --out "$app/Contents/Resources/Tray.png" >/dev/null
for size in 16 32 128 256 512; do
    for scale in 1 2; do
        suffix=""
        if [[ $scale == 2 ]]; then suffix="@2x"; fi
        sips -z "$((size*scale))" "$((size*scale))" "$app/Contents/Resources/Tray.png" \
            --out "$icons/icon_${size}x${size}${suffix}.png" >/dev/null
    done
done
iconutil -c icns "$icons" -o "$app/Contents/Resources/ZedSnap.icns"
for generated in "$icons"/*.png; do unlink "$generated"; done
rmdir "$icons"
swiftc -O -import-objc-header core/include/zedsnap.h "$CARGO_TARGET_DIR/release/libzedsnap_core.a" -target "$(uname -m)-apple-macosx14.0" -module-cache-path artifacts/macos/ModuleCache \
    src/ZedSnapMac/*.swift -o "$app/Contents/MacOS/ZedSnap"
echo "Signing ZedSnap with $identity"
codesign --force --sign "$identity" "$app"
codesign --verify --strict "$app"
"$app/Contents/MacOS/ZedSnap" --self-test

# Replace the bundle as a unit so stale resources cannot invalidate its signature.
swift -module-cache-path artifacts/macos/ModuleCache - "$app" artifacts/macos/ZedSnap.app <<'SWIFT'
import Foundation
let manager = FileManager.default
let source = URL(fileURLWithPath: CommandLine.arguments[1])
let destination = URL(fileURLWithPath: CommandLine.arguments[2])
if manager.fileExists(atPath: destination.path) {
    _ = try manager.replaceItemAt(destination, withItemAt: source, options: .usingNewMetadataOnly)
} else {
    try manager.moveItem(at: source, to: destination)
}
SWIFT
rmdir "$stage"
