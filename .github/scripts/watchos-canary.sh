#!/usr/bin/env bash
# The watchOS canary: builds the Counter sample for the watchOS simulator with the dotnet on PATH (or $DOTNET),
# starts it, clicks "+1" and checks that the page shows "Count: 1". Then it runs tests/Watchious.Device.Tests, with a call into each of
# Apple's frameworks that the README names. Watchious starts .NET for iOS through internal
# functions (platforms/watchOS/Host/StartRuntime.c) that a new .NET for iOS version can change, so this runs on each
# new version before it goes into WatchiousTestedIOSSdkVersions. Used by .github/workflows/watchos-canary.yml, and
# runnable on any Mac with Xcode and the ios and android workloads:
#
#   .github/scripts/watchos-canary.sh [app .NET, default net10.0]
#
#   DOTNET          dotnet to build with (default: dotnet)
#   CANARY_LOG_DIR  where the build and app logs go (default: artifacts/canary)
#   EXPECT_TESTED   true fails when the .NET for iOS version isn't in WatchiousTestedIOSSdkVersions (default: false)
#   ANY_XCODE       true also builds with another Xcode than the one that .NET for iOS asks for (default: false)
#
# When a version that isn't in WatchiousTestedIOSSdkVersions passes with the Xcode it asks for, the logs get a file
# untested-ios-sdk-version.txt, from which propose-ios-versions.sh adds it.
set -euo pipefail

APP_DOTNET="${1:-net10.0}"
DOTNET="${DOTNET:-dotnet}"
LOG_DIR="${CANARY_LOG_DIR:-artifacts/canary}"
PROJECT=samples/Watchious.Samples.Counter.App/Watchious.Samples.Counter.App.csproj
# The sample's ApplicationId plus .watchkitapp (WatchiousBundleIdentifier).
BUNDLE_ID=com.kebechet.watchious.counter.watchkitapp
XCODE_OPTION=()
[ "${ANY_XCODE:-false}" != true ] || XCODE_OPTION=(-p:ValidateXcodeVersion=false)
mkdir -p "$LOG_DIR"

echo "== .NET $("$DOTNET" --version), $(xcodebuild -version | head -1), app $APP_DOTNET"
"$DOTNET" workload list | grep -E '^(ios|android|maui)' || true
START_MARKER="$LOG_DIR/.started"
touch "$START_MARKER"

# TreatWarningsAsErrors: a new compiler's new warnings in src/ aren't what this looks for.
# Run installs the app on its own watch simulator and launches it with these arguments. MSBuild unescapes %25 to %,
# and the app decodes %20 to the space in "Count: 1".
"$DOTNET" build "$PROJECT" -f "$APP_DOTNET-watchos" -t:Run -nologo \
    "-p:WatchiousAppDotNet=$APP_DOTNET" -p:TreatWarningsAsErrors=false ${XCODE_OPTION[@]+"${XCODE_OPTION[@]}"} \
    "-p:WatchiousLaunchArguments=--watchious-click=+1 --watchious-expect=Count:%25201" \
    2>&1 | tee "$LOG_DIR/build.log"

if [ "${EXPECT_TESTED:-false}" = true ] && grep -q 'warning WATCHIOUS003' "$LOG_DIR/build.log"; then
    echo "::error::This .NET for iOS isn't in WatchiousTestedIOSSdkVersions (WATCHIOUS003 in $LOG_DIR/build.log)."
    exit 1
fi

# Run reports the simulator it launched the app on: "Simulator: <name> (<UDID>)".
DEVICE_ID="$(grep -o 'Simulator: .*' "$LOG_DIR/build.log" | tail -1 | grep -oE '[0-9A-F-]{36}' || true)"
if [ -z "$DEVICE_ID" ]; then
    echo "::error::The build didn't launch the app on a simulator (no 'Simulator:' line in $LOG_DIR/build.log)."
    exit 1
fi

# The automation clicks about 3 s after launch and writes each step to tmp/watchious-automation.log in the app's
# container. Not the unified log: on a fresh CI simulator, `log show` prints the app's lines as <compose failure>.
RESULTS="$LOG_DIR/automation.log"
: > "$RESULTS"
for _ in $(seq 12); do
    sleep 5
    CONTAINER="$(xcrun simctl get_app_container "$DEVICE_ID" "$BUNDLE_ID" data 2>/dev/null || true)"
    if [ -n "$CONTAINER" ] && [ -f "$CONTAINER/tmp/watchious-automation.log" ]; then
        cp "$CONTAINER/tmp/watchious-automation.log" "$RESULTS"
        if grep -q '\[Watchious\] expect Count: 1: ' "$RESULTS"; then
            break
        fi
    fi
done
xcrun simctl spawn "$DEVICE_ID" log show --last 5m --style compact --predicate 'process CONTAINS "Watchious"' \
    > "$LOG_DIR/app.log" 2>&1 || true
find "$HOME/Library/Logs/DiagnosticReports" -name 'Watchious*' -newer "$START_MARKER" -exec cp {} "$LOG_DIR/" \; 2>/dev/null || true

failures=()
grep -q '\[Watchious\] click +1 ' "$RESULTS" \
    || failures+=("the page never showed its +1 button: the app didn't start or C# didn't render")
grep -q '\[Watchious\] expect Count: 1: found' "$RESULTS" \
    || failures+=("after the click the page didn't show 'Count: 1': the click didn't go through C# and back")
if ls "$LOG_DIR"/Watchious*.ips > /dev/null 2>&1; then
    failures+=("the app crashed (crash report in $LOG_DIR)")
fi

if [ ${#failures[@]} -gt 0 ]; then
    for failure in "${failures[@]}"; do
        echo "::error::watchOS canary ($APP_DOTNET): $failure."
    done
    echo "== automation results:"
    cat "$RESULTS"
    echo "== last lines of the app log:"
    tail -40 "$LOG_DIR/app.log"
    exit 1
fi
echo "== watchOS canary ($APP_DOTNET): the app started, rendered its page and handled a click."

# dotnet run shows the app's log until Ctrl+C. It replaces targets of .NET for iOS, which a new version can rename.
"$DOTNET" run --project "$PROJECT" --no-build -f "$APP_DOTNET-watchos" --device "$DEVICE_ID" \
    "-p:WatchiousAppDotNet=$APP_DOTNET" ${XCODE_OPTION[@]+"${XCODE_OPTION[@]}"} -- --watchious-click=+1 \
    > "$LOG_DIR/run.log" 2>&1 < /dev/null &
RUN_PID=$!
for _ in $(seq 60); do
    sleep 2
    if grep -q '\[Watchious\] click +1 ' "$LOG_DIR/run.log" || ! kill -0 "$RUN_PID" 2>/dev/null; then
        break
    fi
done
xcrun simctl terminate "$DEVICE_ID" "$BUNDLE_ID" 2>/dev/null || true
wait "$RUN_PID" || true
if ! grep -q '\[Watchious\] click +1 ' "$LOG_DIR/run.log"; then
    echo "::error::watchOS canary ($APP_DOTNET): dotnet run didn't show the app's log lines."
    tail -40 "$LOG_DIR/run.log"
    exit 1
fi
echo "== watchOS canary ($APP_DOTNET): dotnet run showed the app's log lines."

DEVICE_TESTS=tests/Watchious.Device.Tests
"$DOTNET" build "$DEVICE_TESTS/Watchious.Device.Tests.csproj" -f "$APP_DOTNET-watchos" -c Release -nologo \
    "-p:WatchiousAppDotNet=$APP_DOTNET" -p:TreatWarningsAsErrors=false ${XCODE_OPTION[@]+"${XCODE_OPTION[@]}"} \
    2>&1 | tee "$LOG_DIR/build-device-tests.log"
if ! python3 .github/scripts/run-device-tests.py watchos "$LOG_DIR/device-tests" \
    "$DEVICE_TESTS/bin/Release/$APP_DOTNET-watchos/iossimulator-arm64/"*.app "$DEVICE_ID"; then
    echo "::error::watchOS canary ($APP_DOTNET): the tests of the watch's own APIs failed."
    exit 1
fi
echo "== watchOS canary ($APP_DOTNET): the tests of the watch's own APIs passed."

untested="$(sed -n "s/.*warning WATCHIOUS003: .*hasn't been tested with .NET for iOS \([0-9.]*[0-9]\).*/\1/p" "$LOG_DIR/build.log" | sort -u)"
if [ -n "$untested" ] && [ "${ANY_XCODE:-false}" != true ]; then
    echo "$untested" > "$LOG_DIR/untested-ios-sdk-version.txt"
    echo "== .NET for iOS $untested passed and isn't in WatchiousTestedIOSSdkVersions yet."
fi
