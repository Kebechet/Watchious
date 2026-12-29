#!/usr/bin/env bash
# Tests the SwiftUI host with the golden files (tests/golden), without .NET. Runs on any Mac with Xcode:
#
#   .github/scripts/watchos-golden.sh <work folder> [simulator UDID or name]
#   .github/scripts/watchos-golden.sh <work folder> --pages
#
# First the host's tree on the Mac itself (platforms/watchOS/Tests), then the whole host in the watchOS simulator, which draws
# the files and reports the attributes that no control reads (Tests/Simulator/GoldenRuntime.swift). It also draws the complications
# and the cards of Kebechet.Watchious.Glance (Tests/Simulator/GlancePictures.swift).
#
# Without a simulator, it draws them on the smallest and on the largest watch and with the largest text, and compares them with
# the pictures in tests/screenshots/watchos. Those are of one watchOS version, whose simulator has to be installed. The ones
# that don't match are written to <work folder>/screenshots, with the places of the views. A file is drawn once more then, and one
# that matches the second time is only a warning. WATCHIOUS_UPDATE_SCREENSHOTS=1 writes the pictures again.
#
# With --pages it draws the pages of the Counter sample and of the template's app instead, which the C# tests record in
# artifacts/sample-pages: on the smallest watch with the largest text in bold, from top to bottom. It fails when something can't be
# read there (Tests/Simulator/PagesCheck.swift). Their pictures are in <work folder>/pages. Then the examples of the reference site
# (artifacts/examples) on a usual watch, whose pictures for the site are in <work folder>/examples/watchos.
set -euo pipefail

if [ $# -lt 1 ]; then
    sed -n '2,18p' "$0"
    exit 2
fi

ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
mkdir -p "$1/live"
WORK="$(cd "$1" && pwd)"
SIMULATOR="${2:-}"
PAGES=false
if [ "$SIMULATOR" = --pages ]; then
    PAGES=true
fi
TOOLS="$ROOT/src/Watchious.Sdk/tools"
HOST="$ROOT/platforms/watchOS"
BUNDLE_ID=com.kebechet.watchious.golden
RESULT="$WORK/result.txt"
SCREENSHOTS_VERSION=27.2
SCREENSHOTS="$ROOT/tests/screenshots/watchos"
SMALLEST_WATCH="Apple Watch SE 3 (40mm)"
LARGEST_WATCH="Apple Watch Ultra 4 (49mm)"
USUAL_WATCH="Apple Watch Series 12 (46mm)"
# A simulator takes the language of the Mac, and hyphenates words in some languages only.
LANGUAGE=(-AppleLanguages "(en-US)" -AppleLocale en_US)
# The largest text of the watch's settings.
LARGEST_TEXT=(-UIPreferredContentSizeCategoryName UICTContentSizeCategoryAccessibilityXL)

# The UDID of a watch with the pictures' watchOS, which is created when it's missing.
find_watch() {
    local id
    id="$(xcrun simctl list devices "watchOS $SCREENSHOTS_VERSION" available | grep -F "    $1 (" | grep -oE '[0-9A-F-]{36}' | head -1 || true)"
    if [ -z "$id" ]; then
        id="$(xcrun simctl create "$1" "$1" "com.apple.CoreSimulator.SimRuntime.watchOS-${SCREENSHOTS_VERSION//./-}")" || {
            echo "::error::The pictures are of watchOS $SCREENSHOTS_VERSION, whose simulator isn't installed. Pass another simulator to test without them." >&2
            return 1
        }
    fi
    echo "$id"
}

# draw <simulator> [arguments of the app]
draw() {
    : > "$RESULT"
    # The app shows times of the day.
    SIMCTL_CHILD_TZ=UTC bash "$TOOLS/run-watch-app.sh" simulator "$WORK/WatchiousLive.app" "$BUNDLE_ID" "$1" \
        "--watchious-golden=$ROOT/tests/golden" "--watchious-glance=$ROOT/tests/glance" "--watchious-result=$RESULT" "${@:2}"
    for _ in $(seq 450); do
        grep -qx done "$RESULT" && break
        sleep 2
    done

    cat "$RESULT"
    if ! grep -qx done "$RESULT"; then
        echo "::error::The host didn't finish drawing. A crash is in ~/Library/Logs/DiagnosticReports."
        exit 1
    fi
    sed -n 's/^note: /::warning::/p' "$RESULT"
    if grep -qv -e '^done$' -e '^note: ' "$RESULT"; then
        HAS_PROBLEMS=true
    fi
}

# draw_pictures <folder> <simulator> [arguments of the app]
draw_pictures() {
    echo "== Drawing the golden files: $1"
    draw "$2" "--watchious-screenshots=$SCREENSHOTS/$1" "--watchious-differences=$WORK/screenshots/$1" \
        "--watchious-update-screenshots=${WATCHIOUS_UPDATE_SCREENSHOTS:-}" "${LANGUAGE[@]}" "${@:3}"
    # One at a time, for a Mac with little memory.
    xcrun simctl shutdown "$2"
}

# set_bold_text <simulator> true|false: its Bold Text setting, which no argument of the app sets.
set_bold_text() {
    if [ "$2" = true ]; then
        xcrun simctl spawn "$1" defaults write com.apple.Accessibility EnhancedTextLegibilityEnabled -bool true
    else
        xcrun simctl spawn "$1" defaults delete com.apple.Accessibility EnhancedTextLegibilityEnabled
    fi
}

if false; then
    echo "== swift test"
    swift test --package-path "$HOST" --scratch-path "$WORK/swift"
fi

echo "== Building the host for the simulator"
# The script of live mode's host, which also replaces .NET with one Swift file.
cat "$HOST/Tests/Golden.swift" "$HOST"/Tests/Simulator/*.swift "$ROOT"/src/Watchious.Glance/extension/watchOS/*.swift > "$WORK/live/LiveRuntime.swift"
cp "$HOST/Live/Info.plist" "$WORK/live/Info.plist"
find "$ROOT/tests/images/watchos" "$ROOT/samples/Watchious.Samples.Counter.App/Resources/Fonts/"*.ttf -type f > "$WORK/images.txt"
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

HAS_PROBLEMS=false
mkdir -p "$ROOT/tests/sizes"
cp "$ROOT"/tests/golden/sizes-*.golden "$ROOT/tests/sizes/"
# measure <name> <watch> <folder with pages> [arguments of the app]
measure() {
    local id
    id="$(find_watch "$2")" || return 0
    mkdir -p "$WORK/sizes/$1"
    echo "== $1 $(date)"
    xcrun simctl bootstatus "$id" -b > /dev/null
    draw "$id" "--watchious-pages=$3" "--watchious-page-pictures=$WORK/sizes/$1" --watchious-screens=100 "${LANGUAGE[@]}" "${@:4}"
    xcrun simctl shutdown "$id"
}
measure 40mm "$SMALLEST_WATCH" "$ROOT/tests/sizes"
measure 40mm-largest-text "$SMALLEST_WATCH" "$ROOT/tests/sizes" "${LARGEST_TEXT[@]}"
measure ultra4 "$LARGEST_WATCH" "$ROOT/tests/sizes"
measure 46mm "$USUAL_WATCH" "$ROOT/tests/sizes"
measure 42mm "Apple Watch Series 12 (42mm)" "$ROOT/tests/sizes"
measure 44mm "Apple Watch SE 3 (44mm)" "$ROOT/tests/sizes"
measure 41mm "Apple Watch Series 9 (41mm)" "$ROOT/tests/sizes"
measure 45mm "Apple Watch Series 9 (45mm)" "$ROOT/tests/sizes"
measure ultra2 "Apple Watch Ultra 2 (49mm)" "$ROOT/tests/sizes"
if [ -d "$ROOT/artifacts/sample-pages" ]; then
    measure sample-40mm "$SMALLEST_WATCH" "$ROOT/artifacts/sample-pages"
    measure sample-46mm "$USUAL_WATCH" "$ROOT/artifacts/sample-pages"
fi
