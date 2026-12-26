#!/usr/bin/env bash
# Prints what the headers of an Apple SDK declare in Objective-C, as clang reads them: a line for each framework, class, protocol,
# category, method and property, followed by one for each attribute that makes it unavailable. watchos-apis.cs compares two of them.
#
# apple-declarations.sh <watchos|iphoneos>
set -euo pipefail

SDK_NAME="$1"
case "$SDK_NAME" in
    watchos) PLATFORM=watchos ;;
    iphoneos) PLATFORM=ios ;;
    *) echo "apple-declarations.sh <watchos|iphoneos>" >&2; exit 1 ;;
esac
SDK_ROOT="$(xcrun --sdk "$SDK_NAME" --show-sdk-path)"
SDK_VERSION="$(xcrun --sdk "$SDK_NAME" --show-sdk-version)"

# The order of the frameworks is the same on every Mac then.
export LC_ALL=C
IMPORTS=""
for framework in "$SDK_ROOT"/System/Library/Frameworks/*.framework; do
    name="$(basename "$framework" .framework)"
    echo "@@ $name"
    if [ -f "$framework/Headers/$name.h" ]; then
        IMPORTS+="#import <$name/$name.h>"$'\n'
    fi
done
# clang draws the last declaration as the end of a tree, unlike the others, which the grep below looks for.
IMPORTS+="@class WatchiousLast;"

# A few headers don't compile together, or need C++. clang goes on after an error, up to a limit that is off here.
{ xcrun clang -x objective-c - -fsyntax-only -fno-modules -ferror-limit=0 -w -target "arm64-apple-$PLATFORM$SDK_VERSION" -isysroot "$SDK_ROOT" \
    -Xclang -ast-dump -fno-color-diagnostics <<< "$IMPORTS" 2> /dev/null || true; } |
    grep -E "^\|-|^\| [|\`]-(super )?ObjC(Interface|Method|Property|Protocol)|AvailabilityAttr.* $PLATFORM .*Unavailable"
