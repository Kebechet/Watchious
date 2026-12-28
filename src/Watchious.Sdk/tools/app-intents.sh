# Sourced by link-watch-app.sh and build-watch-extension.sh, which set WATCHIOUS_SDK_NAME, WATCHIOUS_MIN_OS, SDK_ROOT and TARGET_TRIPLE.
#
# watchOS reads an app's App Intents from Metadata.appintents in its bundle, without starting it. Apple's appintentsmetadataprocessor makes
# it from the constant values that the compiler found in the Swift, as in a build of Xcode's:
# https://github.com/swiftlang/swift-build/blob/main/Sources/SWBApplePlatform/AppIntentsMetadataCompiler.swift

# Whether one of the Swift files has App Intents.
uses_app_intents() {
    [ "$#" -gt 0 ] && grep -qE '^[[:space:]]*(@[a-z]+[[:space:]]+)*((public|internal|package|fileprivate|private)[[:space:]]+)?import[[:space:]]+AppIntents([[:space:]]|$)' "$@"
}

# The folder of the Xcode that compiles.
app_intents_toolchain() {
    local compiler
    compiler="$(xcrun --sdk "$WATCHIOUS_SDK_NAME" --find swiftc)"
    printf '%s\n' "${compiler%/usr/bin/swiftc}"
}

# prepare_app_intents <folder>: APP_INTENTS_FLAGS are the compiler's flags that make it write the constant values there.
prepare_app_intents() {
    mkdir -p "$1"
    plutil -extract constValueProtocols json -o "$1/protocols.json" "$(app_intents_toolchain)/usr/share/swift/SwiftConstantValues/AppIntents.json"
    APP_INTENTS_FLAGS=(-emit-const-values -emit-const-values-path "$1/values.swiftconstvalues" -const-gather-protocols-list "$1/protocols.json")
}

# extract_app_intents <folder> <module> <Swift files...>: writes Metadata.appintents into the folder, or nothing when they have no intents.
extract_app_intents() {
    local folder="$1" module="$2"
    shift 2
    printf '%s\n' "$@" > "$folder/sources.txt"
    printf '%s\n' "$folder/values.swiftconstvalues" > "$folder/values.txt"
    if ! xcrun --sdk "$WATCHIOUS_SDK_NAME" appintentsmetadataprocessor \
        --toolchain-dir "$(app_intents_toolchain)" \
        --module-name "$module" \
        --sdk-root "$SDK_ROOT" \
        --xcode-version "$(xcodebuild -version | sed -n 's/^Build version //p')" \
        --platform-family watchOS \
        --deployment-target "$WATCHIOUS_MIN_OS" \
        --target-triple "$TARGET_TRIPLE" \
        --output "$folder" \
        --source-file-list "$folder/sources.txt" \
        --swift-const-vals-list "$folder/values.txt" \
        --compile-time-extraction \
        --deployment-aware-processing \
        --no-app-shortcuts-localization \
        --force > "$folder/processor.log" 2>&1; then
        cat "$folder/processor.log" >&2
        exit 1
    fi
}
