#!/usr/bin/env bash
# Builds an extension of a watch app, such as the one with its complications and widgets, from a folder of Swift files, or takes one that
# is built already. complete-watch-app.sh puts it into the app and signs it. Called by Watchious.Sdk.watchOS.Extensions.targets, which
# passes:
#   WATCHIOUS_EXTENSION       the folder, or an .appex
#   WATCHIOUS_EXTENSION_NAME  the name of the bundle, its executable and its Swift module
#   WATCHIOUS_EXTENSION_ID    its bundle identifier
#   WATCHIOUS_DISPLAY_NAME    the name that the watch shows
#   WATCHIOUS_INFO_PLIST      its own Info.plist, which write-declarations.py wrote (its keys win)
#   WATCHIOUS_ENTITLEMENTS    its entitlements plist (in the simulator they are in the executable)
#   WATCHIOUS_SDK_NAME        watchos or watchsimulator
#   WATCHIOUS_MIN_OS          minimum watchOS version
#   WATCHIOUS_CONFIGURATION   the build configuration (Debug compiles with DEBUG)
#   WATCHIOUS_WORK_DIR        intermediate directory of this extension
#   WATCHIOUS_OUTPUT          .appex to write, with its .dSYM beside it
set -euo pipefail

SOURCE="${WATCHIOUS_EXTENSION%/}"
OUTPUT="$WATCHIOUS_OUTPUT"
PLIST="$OUTPUT/Info.plist"
WORK="$WATCHIOUS_WORK_DIR"
mkdir -p "$WORK" "$(dirname "$OUTPUT")"
rm -rf "$OUTPUT" "$OUTPUT.dSYM"

if [[ "$SOURCE" == *.appex ]]; then
    ditto "$SOURCE" "$OUTPUT"
    plutil -replace CFBundleIdentifier -string "$WATCHIOUS_EXTENSION_ID" "$PLIST"
    exit 0
fi

SDK_ROOT="$(xcrun --sdk "$WATCHIOUS_SDK_NAME" --show-sdk-path)"
TARGET_TRIPLE="arm64-apple-watchos${WATCHIOUS_MIN_OS}"
LINK_FLAGS=()
if [ "$WATCHIOUS_SDK_NAME" = "watchsimulator" ]; then
    TARGET_TRIPLE="$TARGET_TRIPLE-simulator"
    # The simulator reads them from the executable, and wants the identifier that a provisioning profile gives a real watch
    # (link-watch-app.sh).
    plutil -convert xml1 -o "$WORK/simulator.entitlements" "$WATCHIOUS_ENTITLEMENTS"
    plutil -replace application-identifier -string "FAKETEAMID.$WATCHIOUS_EXTENSION_ID" "$WORK/simulator.entitlements"
    LINK_FLAGS=(-Xlinker -sectcreate -Xlinker __TEXT -Xlinker __entitlements -Xlinker "$WORK/simulator.entitlements")
fi
DEBUG_FLAGS=()
if [ "$(printf '%s' "$WATCHIOUS_CONFIGURATION" | tr '[:upper:]' '[:lower:]')" = "debug" ]; then
    DEBUG_FLAGS=(-D DEBUG)
fi

SWIFT=()
while IFS= read -r -d '' file; do
    SWIFT+=("$file")
done < <(find "$SOURCE" -name '*.swift' -type f -print0 | sort -z)

# It compiles only when something changed, as the host does.
EXECUTABLE="$WORK/$WATCHIOUS_EXTENSION_NAME"
key="$({
    printf '%s\n' "$SDK_ROOT" "$TARGET_TRIPLE" "$WATCHIOUS_EXTENSION_ID" "${DEBUG_FLAGS[@]+"${DEBUG_FLAGS[@]}"}"
    xcrun --sdk "$WATCHIOUS_SDK_NAME" --show-sdk-build-version
    xcrun --sdk "$WATCHIOUS_SDK_NAME" swiftc --version 2>&1
    shasum "$0" "$WATCHIOUS_ENTITLEMENTS" "${SWIFT[@]}"
} | shasum)"
if [ "$(cat "$WORK/key" 2> /dev/null || true)" != "$key" ]; then
    echo "Watchious: compiling the extension $WATCHIOUS_EXTENSION_NAME."
    rm -f "$WORK/key"
    # An extension starts in Foundation's NSExtensionMain, which finds the @main widget bundle. Xcode links it the same way.
    xcrun --sdk "$WATCHIOUS_SDK_NAME" swiftc \
        -target "$TARGET_TRIPLE" \
        -parse-as-library -application-extension \
        -module-name "$(printf '%s' "$WATCHIOUS_EXTENSION_NAME" | tr -c 'A-Za-z0-9_' '_')" \
        -O -g -whole-module-optimization \
        "${DEBUG_FLAGS[@]+"${DEBUG_FLAGS[@]}"}" \
        "${SWIFT[@]}" \
        "${LINK_FLAGS[@]+"${LINK_FLAGS[@]}"}" \
        -framework Foundation \
        -Xlinker -e -Xlinker _NSExtensionMain \
        -Xlinker -dead_strip \
        -o "$EXECUTABLE"
    [ -d "$EXECUTABLE.dSYM" ] || { echo "Watchious: swiftc made no symbols of the extension $WATCHIOUS_EXTENSION_NAME." >&2; exit 1; }
    xcrun strip -S "$EXECUTABLE"
    printf '%s\n' "$key" > "$WORK/key"
fi
mkdir -p "$OUTPUT"
cp "$EXECUTABLE" "$OUTPUT/$WATCHIOUS_EXTENSION_NAME"
ditto "$EXECUTABLE.dSYM" "$OUTPUT.dSYM"

# Its pictures, colors and texts. The other files go into it as they are.
(cd "$SOURCE" && find . -type f ! -name '*.swift' ! -name '.*' ! -path './Info.plist' ! -path './Entitlements.plist' ! -path '*.xcassets/*' \
    ! -name '*.xcstrings' -print0) | while IFS= read -r -d '' file; do
    mkdir -p "$OUTPUT/$(dirname "$file")"
    cp "$SOURCE/$file" "$OUTPUT/$file"
done
find "$SOURCE" -name '*.xcstrings' -type f -print0 | while IFS= read -r -d '' file; do
    xcrun xcstringstool compile --output-directory "$OUTPUT" "$file"
done
cat > "$WORK/Info.plist" <<EOF
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
    <key>CFBundleInfoDictionaryVersion</key>
    <string>6.0</string>
    <key>CFBundlePackageType</key>
    <string>XPC!</string>
    <key>NSExtension</key>
    <dict>
        <key>NSExtensionPointIdentifier</key>
        <string>com.apple.widgetkit-extension</string>
    </dict>
</dict>
</plist>
EOF
plutil -insert CFBundleDisplayName -string "$WATCHIOUS_DISPLAY_NAME" "$WORK/Info.plist"
cp "$WATCHIOUS_INFO_PLIST" "$PLIST"
plutil -convert xml1 "$PLIST"
/usr/libexec/PlistBuddy -c "Merge '$WORK/Info.plist'" "$PLIST" > /dev/null
assets="$SOURCE/Assets.xcassets"
if [ -d "$assets" ]; then
    # The two colors that Xcode's template for widgets has.
    COLOR_FLAGS=()
    [ -d "$assets/AccentColor.colorset" ] && COLOR_FLAGS+=(--accent-color AccentColor)
    [ -d "$assets/WidgetBackground.colorset" ] && COLOR_FLAGS+=(--widget-background-color WidgetBackground)
    xcrun actool "$assets" --compile "$OUTPUT" --platform "$WATCHIOUS_SDK_NAME" --target-device watch \
        --minimum-deployment-target "$WATCHIOUS_MIN_OS" "${COLOR_FLAGS[@]+"${COLOR_FLAGS[@]}"}" --output-partial-info-plist "$WORK/assets.plist" \
        --output-format human-readable-text --errors --warnings > "$WORK/actool.log" || { cat "$WORK/actool.log"; exit 1; }
    /usr/libexec/PlistBuddy -c "Merge '$WORK/assets.plist'" "$PLIST" > /dev/null
fi
plutil -replace CFBundleIdentifier -string "$WATCHIOUS_EXTENSION_ID" "$PLIST"
plutil -replace CFBundleExecutable -string "$WATCHIOUS_EXTENSION_NAME" "$PLIST"
plutil -replace CFBundleName -string "$WATCHIOUS_EXTENSION_NAME" "$PLIST"
