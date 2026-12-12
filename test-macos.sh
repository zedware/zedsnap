#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
export CARGO_TARGET_DIR="$PWD/artifacts/macos/core"
cargo test --locked --offline --manifest-path core/Cargo.toml
cargo build --locked --offline --manifest-path core/Cargo.toml
swiftc -module-cache-path artifacts/macos/ModuleCache \
    -import-objc-header core/include/zedsnap.h tests/MosaicBridge.swift \
    "$CARGO_TARGET_DIR/debug/libzedsnap_core.a" -o artifacts/macos/MosaicBridge
artifacts/macos/MosaicBridge
swiftc -module-cache-path artifacts/macos/ModuleCache src/ZedSnapMac/Selection.swift \
    tests/SelectionMac.swift -o artifacts/macos/SelectionTests
artifacts/macos/SelectionTests
swiftc -D CAPTURE_TEST -import-objc-header core/include/zedsnap.h "$CARGO_TARGET_DIR/debug/libzedsnap_core.a" -module-cache-path artifacts/macos/ModuleCache src/ZedSnapMac/*.swift \
    tests/CaptureMac.swift -o artifacts/macos/CaptureTests
artifacts/macos/CaptureTests
