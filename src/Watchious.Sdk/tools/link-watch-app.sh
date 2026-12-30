#!/usr/bin/env bash
# Relinks the native output of .NET for iOS (NativeAOT code, Microsoft's runtime glue, the .NET runtime libraries)
# into a watchOS executable together with the SwiftUI host. Called by Watchious.Sdk.watchOS.targets, which passes:
#   WATCHIOUS_SDK_NAME        watchos or watchsimulator
#   WATCHIOUS_MIN_OS          minimum watchOS version
#   WATCHIOUS_HOST_DIR        SwiftUI host sources (*.swift, *.c, Watchious.h)
#   WATCHIOUS_TOOLS_DIR       this directory (host-permission-flags.sh, app-intents.sh, retag-macho.py)
#   WATCHIOUS_WORK_DIR        intermediate directory
#   WATCHIOUS_OUTPUT          executable to write
#   WATCHIOUS_START_UP_OBJECT the host's StartRuntime.c, compiled by check-start-up-functions.sh
#   WATCHIOUS_INPUTS_FILE     object files and static libraries .NET for iOS links, one per line
#   WATCHIOUS_LIBRARIES_FILE  static libraries of the app and its packages, one per line, each with what its NativeReference says:
#                             path|ForceLoad|Frameworks|WeakFrameworks|LinkerFlags
#   WATCHIOUS_FLAGS_FILE      its linker flags, one per line
#   WATCHIOUS_FRAMEWORKS_FILE its frameworks, one per line, each with whether the app also starts without it: name|true
#   WATCHIOUS_ENTITLEMENTS    the app's entitlements plist, if any
#   WATCHIOUS_BUNDLE_ID       the watch app's bundle identifier
#   WATCHIOUS_EXTRA_SOURCES_FILE Swift and C files optional packages add to the host, one per line, and the generated
#                             lists of their host extensions and native views
#   WATCHIOUS_HOST_CONSTANTS  what these packages need compiled into the host, separated by spaces
#   WATCHIOUS_CONFIGURATION   the build configuration (Debug compiles the host with DEBUG)
#   WATCHIOUS_INFO_PLIST      the app's Info.plist, if any
set -euo pipefail

SDK_ROOT="$(xcrun --sdk "$WATCHIOUS_SDK_NAME" --show-sdk-path)"
SDK_VERSION="$(xcrun --sdk "$WATCHIOUS_SDK_NAME" --show-sdk-version)"
if [ "$WATCHIOUS_SDK_NAME" = "watchsimulator" ]; then
    RETAG_TARGET="watchossimulator"
    TARGET_TRIPLE="arm64-apple-watchos${WATCHIOUS_MIN_OS}-simulator"
else
    RETAG_TARGET="watchos"
    TARGET_TRIPLE="arm64-apple-watchos${WATCHIOUS_MIN_OS}"
fi

INPUTS=()
FORCED=()
FLAGS=()
FRAMEWORKS=()
WEAK_FRAMEWORKS=()

is_one_of() {
    local one="$1" other
    shift
    for other in "$@"; do
        [ "$other" = "$one" ] && return
    done
    return 1
}

# As MSBuild has it, in any case.
is_true() {
    [ "$(printf '%s' "$1" | tr '[:upper:]' '[:lower:]')" = "true" ]
}

add_input() {
    is_one_of "$1" "${INPUTS[@]+"${INPUTS[@]}"}" || INPUTS+=("$1")
}

# .NET for iOS links iPhone-only frameworks too (UIKit, GSS); a watch app links only what watchOS has.
has_framework() {
    if [ ! -d "$SDK_ROOT/System/Library/Frameworks/$1.framework" ]; then
        echo "Watchious: $1.framework doesn't exist on watchOS, so it isn't linked."
        return 1
    fi
}

add_framework() {
    if has_framework "$1" && ! is_one_of "$1" "${FRAMEWORKS[@]+"${FRAMEWORKS[@]}"}"; then
        FRAMEWORKS+=("$1")
    fi
}

add_weak_framework() {
    if has_framework "$1" && ! is_one_of "$1" "${WEAK_FRAMEWORKS[@]+"${WEAK_FRAMEWORKS[@]}"}"; then
        WEAK_FRAMEWORKS+=("$1")
    fi
}

# swiftc links the app, and knows only a few of the linker's flags. The others and their values go past it, with -Xlinker.
value_of=""
add_flag() {
    local flag="$1" option="$value_of" part
    local parts=()
    value_of=""
    case "$option" in
        # The symbol list keeps iPhone entry points alive; the watch app exports nothing.
        -exported_symbols_list) return ;;
        -Xlinker) FLAGS+=(-Xlinker "$flag"); return ;;
        -framework) add_framework "$flag"; return ;;
        -weak_framework) add_weak_framework "$flag"; return ;;
        -force_load) add_input "$flag"; FORCED+=("$flag"); return ;;
    esac
    case "$flag" in
        -exported_symbols_list|-Xlinker|-framework|-weak_framework|-force_load) value_of="$flag" ;;
        -Wl,*)
            IFS=, read -r -a parts <<< "${flag#-Wl,}"
            for part in "${parts[@]}"; do
                add_flag "$part"
            done
            ;;
        # iPhone Swift library paths; swiftc adds the watchOS ones.
        -L*) ;;
        -dead_strip) ;;
        *.a|*.o) add_input "$flag" ;;
        # Apple SDKs no longer ship libstdc++; clang++ maps it to libc++, swiftc doesn't.
        -lstdc++) add_flag "-lc++" ;;
        -l*) is_one_of "$flag" "${FLAGS[@]+"${FLAGS[@]}"}" || FLAGS+=("$flag") ;;
        # clang takes the name of a symbol right after -u, the linker only as the next argument.
        -u_*) FLAGS+=(-Xlinker -u -Xlinker "${flag#-u}") ;;
        *) FLAGS+=(-Xlinker "$flag") ;;
    esac
}

while IFS= read -r input || [ -n "$input" ]; do
    [ -n "$input" ] && add_input "$input"
done < "$WATCHIOUS_INPUTS_FILE"

while IFS='|' read -r library is_forced frameworks weak_frameworks flags || [ -n "$library" ]; do
    [ -z "$library" ] && continue
    add_input "$library"
    if is_true "$is_forced"; then
        FORCED+=("$library")
    fi
    for framework in $frameworks; do
        add_framework "$framework"
    done
    for framework in $weak_frameworks; do
        add_weak_framework "$framework"
    done
    # xargs, as a flag with spaces in it has quotes around it.
    while IFS= read -r flag; do
        if [ -n "$flag" ]; then
            add_flag "$flag"
        fi
    done < <(printf '%s' "$flags" | xargs -n 1 printf '%s\n')
done < "$WATCHIOUS_LIBRARIES_FILE"

while IFS= read -r flag || [ -n "$flag" ]; do
    [ -n "$flag" ] && add_flag "$flag"
done < "$WATCHIOUS_FLAGS_FILE"

while IFS='|' read -r framework is_weak || [ -n "$framework" ]; do
    [ -z "$framework" ] && continue
    if is_true "$is_weak"; then
        add_weak_framework "$framework"
    else
        add_framework "$framework"
    fi
done < "$WATCHIOUS_FRAMEWORKS_FILE"

NATIVE_DIR="$WATCHIOUS_WORK_DIR/native"
HOST_OBJECT_DIR="$WATCHIOUS_WORK_DIR/host"
mkdir -p "$NATIVE_DIR"

python3 "$WATCHIOUS_TOOLS_DIR/retag-macho.py" --target "$RETAG_TARGET" --minos "$WATCHIOUS_MIN_OS" --sdk "$SDK_VERSION" \
    --output-dir "$NATIVE_DIR" --outputs-file "$WATCHIOUS_WORK_DIR/retagged.txt" "${INPUTS[@]}" > "$WATCHIOUS_WORK_DIR/retag.log"
RETAGGED=()
index=0
while IFS= read -r output; do
    if is_one_of "${INPUTS[$index]}" "${FORCED[@]+"${FORCED[@]}"}"; then
        RETAGGED+=(-Xlinker -force_load -Xlinker "$output")
    else
        RETAGGED+=("$output")
    fi
    index=$((index + 1))
done < "$WATCHIOUS_WORK_DIR/retagged.txt"

EXTRA_SWIFT=()
EXTRA_C=()
if [ -n "${WATCHIOUS_EXTRA_SOURCES_FILE:-}" ] && [ -f "$WATCHIOUS_EXTRA_SOURCES_FILE" ]; then
    while IFS= read -r source || [ -n "$source" ]; do
        source="${source%$'\r'}"
        case "$source" in
            *.swift) EXTRA_SWIFT+=("$source") ;;
            *.c) EXTRA_C+=("$source") ;;
        esac
    done < "$WATCHIOUS_EXTRA_SOURCES_FILE"
fi

FRAMEWORK_FLAGS=()
for framework in "${FRAMEWORKS[@]+"${FRAMEWORKS[@]}"}"; do
    FRAMEWORK_FLAGS+=(-framework "$framework")
done
for framework in "${WEAK_FRAMEWORKS[@]+"${WEAK_FRAMEWORKS[@]}"}"; do
    FRAMEWORK_FLAGS+=(-Xlinker -weak_framework -Xlinker "$framework")
done

# In the simulator, entitlements (HealthKit, app groups...) are read from a section of the executable rather than
# from its ad hoc signature, so they go in at link time, as Xcode does it.
ENTITLEMENT_FLAGS=()
if [ "$WATCHIOUS_SDK_NAME" = "watchsimulator" ] && [ -n "${WATCHIOUS_ENTITLEMENTS:-}" ]; then
    plutil -convert xml1 -o "$WATCHIOUS_WORK_DIR/simulator.entitlements" "$WATCHIOUS_ENTITLEMENTS"
    # Capabilities such as HealthKit refuse an app without an application identifier, which on a watch comes from
    # the provisioning profile. The simulator has none and checks no team, so a placeholder team prefix does.
    if ! plutil -extract application-identifier raw "$WATCHIOUS_WORK_DIR/simulator.entitlements" > /dev/null 2>&1; then
        plutil -insert application-identifier -string "FAKETEAMID.${WATCHIOUS_BUNDLE_ID:?}" "$WATCHIOUS_WORK_DIR/simulator.entitlements"
    fi
    ENTITLEMENT_FLAGS=(-Xlinker -sectcreate -Xlinker __TEXT -Xlinker __entitlements
        -Xlinker "$WATCHIOUS_WORK_DIR/simulator.entitlements")
fi

# A debug build shows what the host doesn't know (an unknown control) in place, not only in the log.
DEBUG_FLAGS=()
# Without case, as MSBuild compares the configuration.
if [ "$(printf '%s' "${WATCHIOUS_CONFIGURATION:-}" | tr '[:upper:]' '[:lower:]')" = "debug" ]; then
    DEBUG_FLAGS=(-D DEBUG)
fi

# PERMISSION_FLAGS
. "$WATCHIOUS_TOOLS_DIR/host-permission-flags.sh"

# Callbacks that only an app with a package that asks for them gets (Watchious.Sdk.HostExtensions.targets).
CONSTANT_FLAGS=()
for constant in ${WATCHIOUS_HOST_CONSTANTS:-}; do
    CONSTANT_FLAGS+=(-D "$constant")
done

# For complete-watch-app.sh. The host itself has none, but an optional package and an app's own Swift can have them.
. "$WATCHIOUS_TOOLS_DIR/app-intents.sh"
APP_INTENTS_FLAGS=()
HAS_APP_INTENTS=false
if uses_app_intents "${EXTRA_SWIFT[@]+"${EXTRA_SWIFT[@]}"}"; then
    HAS_APP_INTENTS=true
fi

# The host compiles only when something it is made of changed, which a change of the app's C# is not: this takes
# longer than the rest of the link. -g is for crash reports: .NET for iOS moves the debug information into the app's .dSYM.
SWIFT_FLAGS=("${DEBUG_FLAGS[@]+"${DEBUG_FLAGS[@]}"}" "${PERMISSION_FLAGS[@]+"${PERMISSION_FLAGS[@]}"}"
    "${CONSTANT_FLAGS[@]+"${CONSTANT_FLAGS[@]}"}")
HOST_SOURCES=("$WATCHIOUS_HOST_DIR"/*.c "$WATCHIOUS_HOST_DIR"/*.h "$WATCHIOUS_HOST_DIR"/*.swift
    "${EXTRA_C[@]+"${EXTRA_C[@]}"}" "${EXTRA_SWIFT[@]+"${EXTRA_SWIFT[@]}"}")
HOST_KEY="$({
    printf '%s\n' "$SDK_ROOT" "$TARGET_TRIPLE" "${SWIFT_FLAGS[@]+"${SWIFT_FLAGS[@]}"}"
    xcrun --sdk "$WATCHIOUS_SDK_NAME" --show-sdk-build-version
    xcrun --sdk "$WATCHIOUS_SDK_NAME" swiftc --version 2>&1
    shasum "$0" "$WATCHIOUS_TOOLS_DIR/app-intents.sh" "${HOST_SOURCES[@]}"
} | shasum)"
if [ "$(cat "$HOST_OBJECT_DIR/key" 2>/dev/null || true)" != "$HOST_KEY" ]; then
    echo "Watchious: compiling the watch app's SwiftUI host. Later builds use it again until its sources, its settings or Xcode change."
    rm -rf "$HOST_OBJECT_DIR"
    mkdir -p "$HOST_OBJECT_DIR/c" "$HOST_OBJECT_DIR/swift"
    # With a number, as two packages can have files of the same name.
    index=0
    for source in "$WATCHIOUS_HOST_DIR"/*.c "${EXTRA_C[@]+"${EXTRA_C[@]}"}"; do
        [ "$source" != "$WATCHIOUS_HOST_DIR/StartRuntime.c" ] || continue
        index=$((index + 1))
        xcrun --sdk "$WATCHIOUS_SDK_NAME" clang -target "$TARGET_TRIPLE" -O2 -g -I "$WATCHIOUS_HOST_DIR" -c "$source" \
            -o "$HOST_OBJECT_DIR/c/$index-$(basename "${source%.c}").o"
    done
    if [ "$HAS_APP_INTENTS" = true ]; then
        prepare_app_intents "$HOST_OBJECT_DIR/app-intents"
    fi
    # .NET for iOS's generated main.arm64.o defines an iPhone main(); the SwiftUI host gets its own entry point name.
    # With threads, swiftc writes an object file per source into the current directory.
    (
        cd "$HOST_OBJECT_DIR/swift"
        xcrun --sdk "$WATCHIOUS_SDK_NAME" swiftc -c \
            -target "$TARGET_TRIPLE" \
            -parse-as-library \
            -O -g \
            -whole-module-optimization -num-threads "$(sysctl -n hw.activecpu)" \
            "${SWIFT_FLAGS[@]+"${SWIFT_FLAGS[@]}"}" \
            "${APP_INTENTS_FLAGS[@]+"${APP_INTENTS_FLAGS[@]}"}" \
            -import-objc-header "$WATCHIOUS_HOST_DIR/Watchious.h" \
            -Xfrontend -entry-point-function-name -Xfrontend watchious_main \
            "$WATCHIOUS_HOST_DIR"/*.swift \
            "${EXTRA_SWIFT[@]+"${EXTRA_SWIFT[@]}"}"
    )
    if [ "$HAS_APP_INTENTS" = true ]; then
        # main is the name that swiftc gives a module without one.
        extract_app_intents "$HOST_OBJECT_DIR/app-intents" main "$WATCHIOUS_HOST_DIR"/*.swift "${EXTRA_SWIFT[@]}"
    fi
    # Last, so that a compile that fails or is stopped runs again.
    printf '%s\n' "$HOST_KEY" > "$HOST_OBJECT_DIR/key"
fi

mkdir -p "$(dirname "$WATCHIOUS_OUTPUT")"
xcrun --sdk "$WATCHIOUS_SDK_NAME" swiftc \
    -target "$TARGET_TRIPLE" \
    "$WATCHIOUS_START_UP_OBJECT" \
    "$HOST_OBJECT_DIR"/c/*.o \
    "$HOST_OBJECT_DIR"/swift/*.o \
    "${RETAGGED[@]}" \
    "${FRAMEWORK_FLAGS[@]+"${FRAMEWORK_FLAGS[@]}"}" \
    "${FLAGS[@]+"${FLAGS[@]}"}" \
    "${ENTITLEMENT_FLAGS[@]+"${ENTITLEMENT_FLAGS[@]}"}" \
    -Xlinker -e -Xlinker _watchious_main \
    -Xlinker -dead_strip \
    -o "$WATCHIOUS_OUTPUT"
