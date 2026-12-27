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

result=0
xcodebuild test -project "$root/platforms/watchOS/Tests/Touches/Touches.xcodeproj" -scheme Touches -destination "platform=watchOS Simulator,id=$watch" \
    -derivedDataPath "$work/build" -resultBundlePath "$work/Touches.xcresult" > "$work/xcodebuild.log" 2>&1 || result=$?
large="$(xcrun simctl list devices available | sed -n 's/.*Apple Watch Ultra [34] (49mm) (\([0-9A-F-]\{36\}\)).*/\1/p' | tail -1)"
xcrun simctl list devices available | grep Watch || true
if [ -n "$large" ]; then
    xcrun simctl bootstatus "$large" -b > /dev/null || true
    xcrun simctl install "$large" "$app" || true
    xcodebuild test -project "$root/platforms/watchOS/Tests/Touches/Touches.xcodeproj" -scheme Touches -destination "platform=watchOS Simulator,id=$large" \
        -only-testing:Touches/TouchTests/testXDistances -derivedDataPath "$work/build" > "$work/xcodebuild-large.log" 2>&1 || true
    xcrun simctl spawn "$large" log show --last 45m --style compact --predicate 'eventMessage CONTAINS "TOUCHLOG"' > "$work/touchlog-large.txt" 2>&1 || true
    grep -E "TOUCHES|error:|Test Case|\*\* TEST" "$work/xcodebuild-large.log" || true
fi
xcrun simctl spawn "$watch" log show --last 45m --style compact --predicate 'eventMessage CONTAINS "TOUCHLOG"' > "$work/touchlog.txt" 2>&1 || true
grep -E "TOUCHES|error:|Test Case|\*\* TEST" "$work/xcodebuild.log" || true
xcrun xcresulttool export attachments --path "$work/Touches.xcresult" --output-path "$work/pictures" || true
exit "$result"
