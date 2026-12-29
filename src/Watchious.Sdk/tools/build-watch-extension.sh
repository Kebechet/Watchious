#!/usr/bin/env bash
# Builds an extension of a watch app, such as the one with its complications and widgets, from a folder of Swift files, or takes one
# that Xcode has built. complete-watch-app.sh puts it into the app, gives it the app's version and signs it. Called by
# Watchious.Sdk.watchOS.Extensions.targets, which passes:
#   WATCHIOUS_EXTENSION        the folder, or an .appex
#   WATCHIOUS_EXTENSION_NAME   the name of the bundle and its executable
#   WATCHIOUS_BUNDLE_ID        its bundle identifier
#   WATCHIOUS_DISPLAY_NAME     the name that the watch shows
#   WATCHIOUS_ENTITLEMENTS     its entitlements plist, if any (in the simulator they are in the executable)
#   WATCHIOUS_SDK_NAME         watchos or watchsimulator
#   WATCHIOUS_MIN_OS           minimum watchOS version
#   WATCHIOUS_CONFIGURATION    the build configuration (Debug compiles with DEBUG)
#   WATCHIOUS_WORK_DIR         intermediate directory of this extension
#   WATCHIOUS_OUTPUT           .appex to write, with its .dSYM beside it
set -euo pipefail

SOURCE="${WATCHIOUS_EXTENSION%/}"
OUTPUT="$WATCHIOUS_OUTPUT"
PLIST="$OUTPUT/Info.plist"
WORK="$WATCHIOUS_WORK_DIR"
mkdir -p "$WORK"
rm -rf "$OUTPUT" "$OUTPUT.dSYM"

if [[ "$SOURCE" == *.appex ]]; then
    ditto "$SOURCE" "$OUTPUT"
    if [ -d "$SOURCE.dSYM" ]; then
        ditto "$SOURCE.dSYM" "$OUTPUT.dSYM"
    fi
    plutil -replace CFBundleIdentifier -string "$WATCHIOUS_BUNDLE_ID" "$PLIST"
    exit 0
fi

TARGET_TRIPLE="arm64-apple-watchos${WATCHIOUS_MIN_OS}"
LINK_FLAGS=()
if [ "$WATCHIOUS_SDK_NAME" = "watchsimulator" ]; then
    TARGET_TRIPLE="$TARGET_TRIPLE-simulator"
    # The simulator reads them from the executable, and wants the identifier that a provisioning profile gives a real watch
    # (link-watch-app.sh).
    if [ -n "${WATCHIOUS_ENTITLEMENTS:-}" ]; then
        plutil -convert xml1 -o "$WORK/simulator.entitlements" "$WATCHIOUS_ENTITLEMENTS"
    else
        plutil -create xml1 "$WORK/simulator.entitlements"
    fi
    plutil -replace application-identifier -string "FAKETEAMID.$WATCHIOUS_BUNDLE_ID" "$WORK/simulator.entitlements"
    LINK_FLAGS=(-Xlinker -sectcreate -Xlinker __TEXT -Xlinker __entitlements -Xlinker "$WORK/simulator.entitlements")
fi
if [ "$(printf '%s' "$WATCHIOUS_CONFIGURATION" | tr '[:upper:]' '[:lower:]')" = "debug" ]; then
    LINK_FLAGS+=(-D DEBUG)
fi

SWIFT=()
while IFS= read -r -d '' file; do
    SWIFT+=("$file")
done < <(find "$SOURCE" -name '*.swift' -type f -print0 | sort -z)

MODULE="$(printf '%s' "$WATCHIOUS_EXTENSION_NAME" | tr -c 'A-Za-z0-9_' '_')"
SDK_ROOT="$(xcrun --sdk "$WATCHIOUS_SDK_NAME" --show-sdk-path)"
TOOLS="$(cd "$(dirname "$0")" && pwd)"
. "$TOOLS/app-intents.sh"
APP_INTENTS_FLAGS=()

# It compiles only when something changed, as the host does.
EXECUTABLE="$WORK/$WATCHIOUS_EXTENSION_NAME"
KEY="$({
    printf '%s\n' "$TARGET_TRIPLE" "$WATCHIOUS_BUNDLE_ID" "${LINK_FLAGS[@]+"${LINK_FLAGS[@]}"}"
    xcrun --sdk "$WATCHIOUS_SDK_NAME" --show-sdk-build-version
    xcrun --sdk "$WATCHIOUS_SDK_NAME" swiftc --version 2>&1
    shasum "$0" "$TOOLS/app-intents.sh" "${SWIFT[@]}"
    [ ! -f "$WORK/simulator.entitlements" ] || shasum "$WORK/simulator.entitlements"
} | shasum)"
if [ "$(cat "$WORK/key" 2> /dev/null || true)" != "$KEY" ]; then
    echo "Watchious: compiling the extension $WATCHIOUS_EXTENSION_NAME."
    rm -rf "$WORK/key" "$EXECUTABLE" "$EXECUTABLE.dSYM" "$WORK/app-intents"
    if uses_app_intents "${SWIFT[@]}"; then
        prepare_app_intents "$WORK/app-intents"
    fi
    # An extension starts in Foundation's NSExtensionMain, which finds the type with @main. Xcode links it the same way. Because of -g,
    # swiftc writes the .dSYM too. In the work folder, as Xcode 27.0's swiftc also writes a <module>-1.abi.json into the current one.
    (
        cd "$WORK"
        xcrun --sdk "$WATCHIOUS_SDK_NAME" swiftc \
            -target "$TARGET_TRIPLE" \
            -parse-as-library -application-extension \
            -module-name "$MODULE" \
            -O -g -whole-module-optimization \
            "${SWIFT[@]}" \
            "${LINK_FLAGS[@]+"${LINK_FLAGS[@]}"}" \
            "${APP_INTENTS_FLAGS[@]+"${APP_INTENTS_FLAGS[@]}"}" \
            -framework Foundation \
            -Xlinker -e -Xlinker _NSExtensionMain \
            -Xlinker -dead_strip \
            -o "$EXECUTABLE"
    )
    xcrun strip -S "$EXECUTABLE"
    if [ -d "$WORK/app-intents" ]; then
        extract_app_intents "$WORK/app-intents" "$MODULE" "${SWIFT[@]}"
    fi
    printf '%s\n' "$KEY" > "$WORK/key"
fi
mkdir -p "$OUTPUT"
cp "$EXECUTABLE" "$OUTPUT/$WATCHIOUS_EXTENSION_NAME"
ditto "$EXECUTABLE.dSYM" "$OUTPUT.dSYM"
if [ -d "$WORK/app-intents/Metadata.appintents" ]; then
    ditto "$WORK/app-intents/Metadata.appintents" "$OUTPUT/Metadata.appintents"
fi

# Its texts, its privacy manifest and whatever else is in the folder.
(cd "$SOURCE" && find . -type f ! -name '.*' ! -name '*.swift' ! -name '*.xcstrings' ! -path '*.xcassets/*' ! -path ./Info.plist \
    ! -path ./Entitlements.plist -print0) | while IFS= read -r -d '' file; do
    mkdir -p "$OUTPUT/$(dirname "$file")"
    cp "$SOURCE/$file" "$OUTPUT/$file"
done
find "$SOURCE" -name '*.xcstrings' -type f -print0 | while IFS= read -r -d '' file; do
    xcrun xcstringstool compile --output-directory "$OUTPUT" "$file"
done

# Starts from its own Info.plist, and merges the rest without overwriting its keys.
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
if [ -f "$SOURCE/Info.plist" ]; then
    plutil -convert xml1 -o "$PLIST" "$SOURCE/Info.plist"
else
    plutil -create xml1 "$PLIST"
fi
# The path is quoted inside PlistBuddy's command, which splits at spaces.
/usr/libexec/PlistBuddy -c "Merge '$WORK/Info.plist'" "$PLIST" > /dev/null
ASSETS="$SOURCE/Assets.xcassets"
if [ -d "$ASSETS" ]; then
    # The two color sets that Xcode's template for widgets has.
    COLOR_FLAGS=()
    [ ! -d "$ASSETS/AccentColor.colorset" ] || COLOR_FLAGS+=(--accent-color AccentColor)
    [ ! -d "$ASSETS/WidgetBackground.colorset" ] || COLOR_FLAGS+=(--widget-background-color WidgetBackground)
    xcrun actool "$ASSETS" --compile "$OUTPUT" --platform "$WATCHIOUS_SDK_NAME" --target-device watch \
        --minimum-deployment-target "$WATCHIOUS_MIN_OS" "${COLOR_FLAGS[@]+"${COLOR_FLAGS[@]}"}" --output-partial-info-plist "$WORK/assets.plist" \
        --output-format human-readable-text --errors --warnings > "$WORK/actool.log" || { cat "$WORK/actool.log"; exit 1; }
    /usr/libexec/PlistBuddy -c "Merge '$WORK/assets.plist'" "$PLIST" > /dev/null
fi
plutil -replace CFBundleIdentifier -string "$WATCHIOUS_BUNDLE_ID" "$PLIST"
plutil -replace CFBundleExecutable -string "$WATCHIOUS_EXTENSION_NAME" "$PLIST"
plutil -replace CFBundleName -string "$WATCHIOUS_EXTENSION_NAME" "$PLIST"
