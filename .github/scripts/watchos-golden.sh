#!/usr/bin/env bash
# Tests the SwiftUI host with the golden files (tests/golden), without .NET. Runs on any Mac with Xcode:
#
#   .github/scripts/watchos-golden.sh <work folder> [simulator UDID or name]
#
# First the host's tree on the Mac itself (platforms/watchOS/Tests), then the whole host in the watchOS simulator, which draws
# the files and reports the attributes that no control reads (Tests/Simulator/GoldenRuntime.swift).
set -euo pipefail

if [ $# -lt 1 ]; then
    sed -n '2,8p' "$0"
    exit 2
fi

ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
mkdir -p "$1/live"
WORK="$(cd "$1" && pwd)"
SIMULATOR="${2:-}"
TOOLS="$ROOT/src/Watchious.Sdk/tools"
HOST="$ROOT/platforms/watchOS"
BUNDLE_ID=com.kebechet.watchious.golden
RESULT="$WORK/result.txt"

echo "== swift test"
swift test --package-path "$HOST" --scratch-path "$WORK/swift"

echo "== Building the host for the simulator"
# The script of live mode's host, which also replaces .NET with one Swift file.
cat "$HOST/Tests/Golden.swift" "$HOST/Tests/Simulator/GoldenRuntime.swift" > "$WORK/live/LiveRuntime.swift"
cp "$HOST/Live/Info.plist" "$WORK/live/Info.plist"
: > "$WORK/images.txt"
WATCHIOUS_SDK_NAME=watchsimulator \
WATCHIOUS_MIN_OS=27.0 \
WATCHIOUS_HOST_DIR="$HOST/Host" \
WATCHIOUS_LIVE_DIR="$WORK/live" \
WATCHIOUS_TOOLS_DIR="$TOOLS" \
WATCHIOUS_WORK_DIR="$WORK/app" \
WATCHIOUS_APP="$WORK/WatchiousLive.app" \
WATCHIOUS_BUNDLE_ID="$BUNDLE_ID" \
WATCHIOUS_IMAGES_FILE="$WORK/images.txt" \
    bash "$TOOLS/build-live-watch-app.sh"

echo "== Drawing the golden files in the simulator"
: > "$RESULT"
bash "$TOOLS/run-watch-app.sh" simulator "$WORK/WatchiousLive.app" "$BUNDLE_ID" "$SIMULATOR" \
    "--watchious-golden=$ROOT/tests/golden" "--watchious-result=$RESULT"
for _ in $(seq 60); do
    grep -qx done "$RESULT" && break
    sleep 2
done

cat "$RESULT"
if ! grep -qx done "$RESULT"; then
    echo "::error::The host didn't finish drawing the golden files. A crash is in ~/Library/Logs/DiagnosticReports."
    exit 1
fi
if grep -qvx done "$RESULT"; then
    echo "::error::The SwiftUI host doesn't draw the golden files as it should, see above."
    exit 1
fi
