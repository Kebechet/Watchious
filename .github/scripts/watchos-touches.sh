#!/usr/bin/env bash
# Touches the Counter sample in the watch simulator as a finger does, and turns the crown (platforms/watchOS/Tests/Touches).
#
# Usage: watchos-touches.sh <the sample's Debug .app> <work folder>
set -euo pipefail

app="$1"
work="$2"
root="$(cd "$(dirname "$0")/../.." && pwd)"
mkdir -p "$work"

watch="$(xcrun simctl list devices booted | sed -n 's/.*Apple Watch.*(\([0-9A-F-]\{36\}\)) (Booted).*/\1/p' | head -1)"
if [ -z "$watch" ]; then
    watch="$(xcrun simctl list devices available | sed -n 's/.*Apple Watch SE 3 (40mm) (\([0-9A-F-]\{36\}\)).*/\1/p' | tail -1)"
    xcrun simctl bootstatus "$watch" -b > /dev/null
fi

identifier() {
    plutil -extract CFBundleIdentifier raw "$1/Info.plist"
}

# The watch asks the extension of an app that is new to it for its widgets, and logs that only for a short time.
xcrun simctl uninstall "$watch" "$(identifier "$app")"
xcrun simctl spawn "$watch" log stream --style compact \
    --predicate '(process == "chronod" AND eventMessage CONTAINS "query") OR eventMessage CONTAINS "atal error"' > "$work/widgets.log" &
stream=$!
trap 'kill "$stream" 2> /dev/null || true' EXIT
for _ in $(seq 30); do
    [ ! -s "$work/widgets.log" ] || break
    sleep 1
done
xcrun simctl spawn "$watch" log stream --style compact --predicate '((process CONTAINS "Watchious" OR process CONTAINS "Counter") AND (subsystem CONTAINS "watchious" OR messageType == error OR messageType == fault)) OR subsystem CONTAINS[c] "appintents" OR subsystem CONTAINS[c] "com.apple.link" OR eventMessage CONTAINS[c] "relevance" OR eventMessage CONTAINS[c] "NSWidgetWantsLocation" OR (process == "chronod" AND eventMessage CONTAINS "watchious")' > "$2/touchlog.txt" 2>&1 &
sleep 3
xcrun simctl install "$watch" "$app"
find "$app" -path "*Metadata.appintents*" -type f; find "$app" -name "*AppShortcuts.strings" -o -name "WatchiousAppIntents.strings"

# xcodebuild refuses a result that is there already.
results="$work/$(date +%s).xcresult"
code=0
# XCUITest itself sometimes can't end the app before a test ("Failed to terminate"), so one that fails is run once more.
xcodebuild test -project "$root/platforms/watchOS/Tests/Touches/Touches.xcodeproj" -scheme Touches \
    -destination "platform=watchOS Simulator,id=$watch" -derivedDataPath "$work/build" -resultBundlePath "$results" \
    -retry-tests-on-failure -test-iterations 2 \
    > "$work/xcodebuild.log" 2>&1 || code=$?
grep -E "error:|Test Case.*(passed|failed)|\*\* TEST" "$work/xcodebuild.log" || true
xcrun xcresulttool export attachments --path "$results" --output-path "$work/pictures" || true

# When an extension crashes, nothing happens to the app: the watch only never offers its widgets.
for extension in "$app"/PlugIns/*.appex; do
    [ -d "$extension" ] || continue
    name="$(basename "$extension" .appex)"
    extension_id="$(identifier "$extension")"
    if grep -qF "$extension_id] query failed" "$work/widgets.log"; then
        echo "::error::the extension $name gave the watch no widgets, probably because it crashed:"
        grep -F -e "$extension_id] query failed" -e " $name[" "$work/widgets.log"
        code=1
    elif ! grep -qF "$extension_id] performing query" "$work/widgets.log"; then
        echo "::error::the watch didn't ask the extension $name for its widgets, so nobody knows whether it works"
        code=1
    fi
done
exit "$code"
