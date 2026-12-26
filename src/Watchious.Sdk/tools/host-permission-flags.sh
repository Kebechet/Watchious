# Sourced by link-watch-app.sh and build-live-watch-app.sh. PERMISSION_FLAGS are the compiler's flags for the host's code that needs a
# text in the app's Info.plist (WATCHIOUS_INFO_PLIST, if any).

# The host's code for the location, the motion data, the microphone and Bluetooth only for an app whose Info.plist explains
# them: App Store Connect refuses code that uses them without the text (ITMS-90683), and watchOS never asks the user without
# it either.
PERMISSION_FLAGS=()
add_permission_flag() {
    plutil -extract "$1" raw "$WATCHIOUS_INFO_PLIST" > /dev/null 2>&1 && PERMISSION_FLAGS+=(-D "$2")
}
if [ -n "${WATCHIOUS_INFO_PLIST:-}" ] && [ -f "$WATCHIOUS_INFO_PLIST" ]; then
    if add_permission_flag NSLocationWhenInUseUsageDescription WATCHIOUS_LOCATION; then
        add_permission_flag NSLocationAlwaysAndWhenInUseUsageDescription WATCHIOUS_LOCATION_ALWAYS || true
    fi
    add_permission_flag NSMotionUsageDescription WATCHIOUS_MOTION_DATA || true
    add_permission_flag NSMicrophoneUsageDescription WATCHIOUS_MICROPHONE || true
    add_permission_flag NSBluetoothAlwaysUsageDescription WATCHIOUS_BLUETOOTH || true
fi
