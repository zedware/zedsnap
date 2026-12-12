#!/bin/bash
# Opt-in desktop test. Run ./build-macos.sh first with a trusted local identity.
set -euo pipefail
cd "$(dirname "$0")/.."
identity=${ZEDSNAP_SIGN_IDENTITY:-$(cat "$HOME/Library/Application Support/ZedSnap/signing-identity")}
[[ "$identity" =~ ^[[:xdigit:]]{40}$ ]] || exit 1
d=$(mktemp -d "$PWD/artifacts/macos/scroll-test.XXXXXXXX")
cleanup() {
    if [[ -n "${pid:-}" ]]; then
        kill "$pid" 2>/dev/null || true
        wait "$pid" 2>/dev/null || true
    fi
    rm -rf "$d"
}
trap cleanup EXIT
app="$d/ZedSnap.app"
ditto artifacts/macos/ZedSnap.app "$app"
swiftc -module-cache-path artifacts/macos/ModuleCache tests/ScrollFixture.swift -o "$d/fixture"
swiftc -O -D LIVE_SCROLL_TEST -import-objc-header core/include/zedsnap.h \
    artifacts/macos/core/release/libzedsnap_core.a -target "$(uname -m)-apple-macosx14.0" \
    -module-cache-path artifacts/macos/ModuleCache src/ZedSnapMac/*.swift tests/LiveScroll.swift \
    -o "$app/Contents/MacOS/ZedSnap"
codesign --force --sign "$identity" "$app"
"$d/fixture" > "$d/log" &
pid=$!
sleep 2
open -n -W --stdout "$d/test" --stderr "$d/error" "$app" --args "$pid" "$(head -1 "$d/log")"
cat "$d/test" "$d/error" "$d/log"
grep -q '^PASS:' "$d/test"
grep -q '^offset 640$' "$d/log"
