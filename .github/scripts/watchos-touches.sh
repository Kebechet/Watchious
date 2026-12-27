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
    -only-testing:Touches/ProbeTests \
    > "$work/xcodebuild.log" 2>&1 || code=$?
xcrun simctl spawn "$watch" log show --last 20m --style compact --predicate 'subsystem == "zz"' > "$work/touchlog.txt" || true
grep -E "ZZ |error:|Test Case.*(passed|failed)|\*\* TEST" "$work/xcodebuild.log" || true
xcrun xcresulttool export attachments --path "$results" --output-path "$work/pictures" || true
exit "$code"
