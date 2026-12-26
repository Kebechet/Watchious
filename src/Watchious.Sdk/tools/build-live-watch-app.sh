#!/usr/bin/env bash
# Builds Watchious Live for watchOS, live mode's host: the SwiftUI host compiled with LiveRuntime.swift and LiveWatch.swift,
# which stand in for the app's .NET code and talk to the app running on a computer. Called by the WatchiousLive target
# (Watchious.Sdk.watchOS.targets), which passes:
#   WATCHIOUS_SDK_NAME        watchos or watchsimulator
#   WATCHIOUS_MIN_OS          minimum watchOS version
#   WATCHIOUS_HOST_DIR        SwiftUI host sources (*.swift, Watchious.h)
#   WATCHIOUS_LIVE_DIR        the live host's own sources (*.swift) and Info.plist
#   WATCHIOUS_TOOLS_DIR       this directory (host-permission-flags.sh, complete-watch-app.sh)
#   WATCHIOUS_WORK_DIR        intermediate directory
#   WATCHIOUS_APP             the .app bundle to write
#   WATCHIOUS_BUNDLE_ID       its bundle identifier
#   WATCHIOUS_INFO_PLIST      the app's Info.plist, if any, with what it declares, such as its runtime session and why it asks for the
#                             location
#   WATCHIOUS_IMAGES_FILE     the app's images (<Image Source>), one per line
#   WATCHIOUS_EXTRA_SOURCES_FILE  the Swift files of the app's native views and the generated one that registers them, one per line
#   WATCHIOUS_SIGN_IDENTITY   signing identity and
#   WATCHIOUS_PROFILE         provisioning profile, for a real watch; the simulator's is signed ad hoc
set -euo pipefail

APP="${WATCHIOUS_APP%/}"
if [ "$WATCHIOUS_SDK_NAME" = "watchsimulator" ]; then
    TARGET_TRIPLE="arm64-apple-watchos${WATCHIOUS_MIN_OS}-simulator"
else
    TARGET_TRIPLE="arm64-apple-watchos${WATCHIOUS_MIN_OS}"
fi

EXTRA_SOURCES=()
if [ -n "${WATCHIOUS_EXTRA_SOURCES_FILE:-}" ]; then
    while IFS= read -r source || [ -n "$source" ]; do
        source="${source%$'\r'}"
        [ -n "$source" ] && EXTRA_SOURCES+=("$source")
    done < "$WATCHIOUS_EXTRA_SOURCES_FILE"
fi

# PERMISSION_FLAGS
. "$WATCHIOUS_TOOLS_DIR/host-permission-flags.sh"

rm -rf "$APP"
mkdir -p "$APP" "$WATCHIOUS_WORK_DIR"
# Only the host's Swift: its C files start .NET, which the live host doesn't have. DEBUG: live mode is for development,
# so the host shows what it doesn't know (an unknown control) in place.
xcrun --sdk "$WATCHIOUS_SDK_NAME" swiftc \
    -target "$TARGET_TRIPLE" \
    -parse-as-library \
    -Onone \
    -D DEBUG \
    ${PERMISSION_FLAGS[@]+"${PERMISSION_FLAGS[@]}"} \
    -import-objc-header "$WATCHIOUS_HOST_DIR/Watchious.h" \
    "$WATCHIOUS_HOST_DIR"/*.swift \
    "${WATCHIOUS_LIVE_DIR%/}"/*.swift \
    ${EXTRA_SOURCES[@]+"${EXTRA_SOURCES[@]}"} \
    -o "$APP/WatchiousLive"
cp "$WATCHIOUS_LIVE_DIR/Info.plist" "$APP/Info.plist"
# watchOS lets an app do only what its Info.plist declares, and here the live host does it for the app. Merge keeps the live host's
# own keys, such as its name.
if [ -n "${WATCHIOUS_INFO_PLIST:-}" ]; then
    /usr/libexec/PlistBuddy -c "Merge '$WATCHIOUS_INFO_PLIST'" "$APP/Info.plist" > /dev/null
fi

# SwiftUI loads them with UIImage(named:) from the bundle, as in the app.
while IFS= read -r image || [ -n "$image" ]; do
    image="${image%$'\r'}"
    [ -n "$image" ] && cp "$image" "$APP/"
done < "$WATCHIOUS_IMAGES_FILE"

# The watchOS Info.plist keys and the signature, as for the app. Debug: the host reaches the computer over plain HTTP
# on the local network (NSAllowsLocalNetworking).
WATCHIOUS_APP="$APP" \
WATCHIOUS_INFO_PLIST="" \
WATCHIOUS_ASSETS="" \
WATCHIOUS_ENTITLEMENTS="" \
WATCHIOUS_COMPANION_ID="" \
WATCHIOUS_CONFIGURATION=Debug \
    bash "$WATCHIOUS_TOOLS_DIR/complete-watch-app.sh"
