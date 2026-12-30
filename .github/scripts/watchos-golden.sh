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
#
# When the app crashes or hangs, <work folder>/unfinished has its crash report or what its threads do, the watch's screen and the app's log.
set -euo pipefail

if [ $# -lt 1 ]; then
    sed -n '2,21p' "$0"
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

# explain_unfinished <simulator> <process of the app>
explain_unfinished() {
    local folder="$WORK/unfinished" report=""
    mkdir -p "$folder"
    xcrun simctl io "$1" screenshot "$folder/screen.png" > /dev/null 2>&1 || true
    if kill -0 "$2" 2>/dev/null; then
        echo "::error::The host didn't finish drawing, but the app still runs: it hangs, or the watch shows something else."
        sample "$2" 3 -file "$folder/threads.txt" > /dev/null 2>&1 || true
        # The main thread comes first.
        sed -n '/^Call graph/,/^Total number/p' "$folder/threads.txt" 2>/dev/null | head -60 || true
    else
        echo "::error::The app has ended before the host had finished drawing."
        # The Mac writes the report a moment later.
        for _ in $(seq 30); do
            report="$(find "$HOME/Library/Logs/DiagnosticReports" -name 'WatchiousLive*.ips' -newer "$WORK/WatchiousLive.app" 2>/dev/null | head -1 || true)"
            [ -z "$report" ] || break
            sleep 1
        done
        if [ -n "$report" ]; then
            cp "$report" "$folder/"
        else
            echo "There is no crash report of it."
        fi
    fi
    cp "$WORK/app.log" "$folder/"
    echo "More about it is in $folder."
}

# draw <simulator> [arguments of the app]
draw() {
    local launched process log
    : > "$RESULT"
    # The app shows times of the day.
    launched="$(SIMCTL_CHILD_TZ=UTC bash "$TOOLS/run-watch-app.sh" simulator "$WORK/WatchiousLive.app" "$BUNDLE_ID" "$1" \
        "--watchious-golden=$ROOT/tests/golden" "--watchious-glance=$ROOT/tests/glance" "--watchious-result=$RESULT" "${@:2}")"
    echo "$launched"
    process="$(sed -n "s/^$BUNDLE_ID: //p" <<< "$launched")"
    # While it runs: on a fresh CI simulator, `log show` afterwards prints the app's lines as <compose failure>.
    xcrun simctl spawn "$1" log stream --style compact --predicate 'process == "WatchiousLive"' > "$WORK/app.log" 2>&1 &
    log=$!
    # Otherwise bash reports the end of it.
    disown "$log"
    for _ in $(seq 2400); do
        grep -qx done "$RESULT" && break
        kill -0 "$process" 2>/dev/null || break
        sleep 2
    done

    cat "$RESULT"
    if ! grep -qx done "$RESULT"; then
        explain_unfinished "$1" "$process"
        kill "$log" 2>/dev/null || true
        exit 1
    fi
    kill "$log" 2>/dev/null || true
    sed -n 's/^note: /::warning::/p' "$RESULT"
    if grep -qv -e '^done$' -e '^note: ' "$RESULT"; then
        HAS_PROBLEMS=true
    fi
}

# draw_pictures <folder> <simulator> [arguments of the app]
draw_pictures() {
    echo "== Drawing the golden files: $1"
    draw "$2" "--watchious-screenshots=$SCREENSHOTS/$1" "--watchious-differences=$WORK/screenshots/$1" \
        "--watchious-minutes=$MINUTES" "--watchious-update-screenshots=${WATCHIOUS_UPDATE_SCREENSHOTS:-}" "${LANGUAGE[@]}" "${@:3}"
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

if [ "$PAGES" = false ]; then
    echo "== swift test"
    echo "Not in this experiment"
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
if [ "$PAGES" = true ]; then
    echo "== Drawing the recorded pages"
    mkdir -p "$WORK/pages" "$WORK/examples/watchos"
    SMALLEST="$(find_watch "$SMALLEST_WATCH")"
    xcrun simctl bootstatus "$SMALLEST" -b > /dev/null
    set_bold_text "$SMALLEST" true
    trap 'set_bold_text "$SMALLEST" false; xcrun simctl shutdown "$SMALLEST"' EXIT
    draw "$SMALLEST" "--watchious-pages=$ROOT/artifacts/sample-pages" "--watchious-page-pictures=$WORK/pages" "${LANGUAGE[@]}" "${LARGEST_TEXT[@]}"
    if [ "$HAS_PROBLEMS" = true ]; then
        echo "::error::Pages of the sample can't be read on the smallest watch with the largest text, see above and their pictures."
        exit 1
    fi
    trap - EXIT
    set_bold_text "$SMALLEST" false
    xcrun simctl shutdown "$SMALLEST"

    echo "== Drawing the examples of the reference site"
    USUAL="$(find_watch "$USUAL_WATCH")"
    trap 'xcrun simctl shutdown "$USUAL"' EXIT
    draw "$USUAL" "--watchious-pages=$ROOT/artifacts/examples" "--watchious-page-pictures=$WORK/examples/watchos" --watchious-screens=1 "${LANGUAGE[@]}"
    if [ "$HAS_PROBLEMS" = true ]; then
        echo "::error::Examples of the reference site can't be read, see above and their pictures."
        exit 1
    fi
    exit 0
fi

if [ -n "$SIMULATOR" ]; then
    echo "== Drawing the golden files in the simulator $SIMULATOR"
    draw "$SIMULATOR"
else
    SMALLEST="$(find_watch "$SMALLEST_WATCH")"
    LARGEST="$(find_watch "$LARGEST_WATCH")"
    for _ in $(seq "$BUSY"); do yes > /dev/null & done
    case "$WATCH" in
        40mm) draw_pictures 40mm "$SMALLEST" ;;
        40mm-largest-text) draw_pictures 40mm-largest-text "$SMALLEST" "${LARGEST_TEXT[@]}" ;;
        49mm) draw_pictures 49mm "$LARGEST" ;;
    esac
    kill $(jobs -p) 2>/dev/null || true
fi
if [ "$HAS_PROBLEMS" = true ]; then
    echo "::error::The SwiftUI host doesn't draw the golden files as it should, see above."
    exit 1
fi
