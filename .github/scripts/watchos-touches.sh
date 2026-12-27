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
xcrun simctl install "$watch" "$app"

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

# The watch asks an app's widgets for their names as soon as it is installed. When their extension crashes, nothing happens to the app:
# the watch only never offers them.
for extension in "$app"/PlugIns/*.appex; do
    [ -d "$extension" ] || continue
    name="$(basename "$extension" .appex)"
    find "$HOME/Library/Logs/DiagnosticReports" -name "$name-*.ips" -newer "$app/Info.plist" > "$work/crashes.txt" || true
    if [ -s "$work/crashes.txt" ]; then
        echo "::error::the extension $name crashed:"
        xcrun simctl spawn "$watch" log show --last 1h --style compact \
            --predicate "process == \"$name\" AND eventMessage CONTAINS \"atal error\"" || true
        mkdir -p "$work/crashes"
        while read -r report; do cp "$report" "$work/crashes"; done < "$work/crashes.txt"
        code=1
    fi
done
exit "$code"
