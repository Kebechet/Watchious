#!/usr/bin/env bash
# Puts dotnet_host_initialize of https://github.com/dotnet/macios/pull/27820, word for word, into the installed .NET for iOS.
set -euo pipefail
SHA=bc2993bd70f7698b1eab90be34daa174746e6f2f
RAW="https://raw.githubusercontent.com/dotnet/macios/$SHA/runtime"
WORK="$RUNNER_TEMP/host-api"
mkdir -p "$WORK/xamarin"
curl -sfL "$RAW/monotouch-main.m" -o "$WORK/monotouch-main.m"
curl -sfL "$RAW/xamarin/dotnet_host.h" -o "$WORK/xamarin/dotnet_host.h"
start="$(grep -n '^ \* The native host (a framework built with BuildAppleNativeHost)' "$WORK/monotouch-main.m" | cut -d: -f1)"
{
    cat <<'PRELUDE'
#include <TargetConditionals.h>
#include <UIKit/UIKit.h>
#include <dlfcn.h>
#include <objc/runtime.h>
#include <pthread.h>
#include "xamarin/xamarin.h"
#include "xamarin/dotnet_host.h"
// What the rest of that pull request adds or a header that isn't shipped has.
#define PRODUCT "Microsoft.iOS"
#define XAMARIN_LAUNCH_TIME_PRINT(x)
#define XamarinLaunchModeHost ((enum XamarinLaunchMode) 2)
static const char *xamarin_host_initialization_error = NULL;
extern "C" void xamarin_initialize_cocoa_threads (void *callback);
@interface XamarinGCSupport : NSObject
@end
PRELUDE
    tail -n "+$((start - 1))" "$WORK/monotouch-main.m"
} > "$WORK/host.m"
for native in "$DOTNET_ROOT"/packs/Microsoft.iOS.Runtime.*-arm64.net*/*/runtimes/*/native; do
    case "$native" in
        */iossimulator-arm64/*) sdk=iphonesimulator; target=arm64-apple-ios17.0-simulator ;;
        */ios-arm64/*) sdk=iphoneos; target=arm64-apple-ios17.0 ;;
        *) continue ;;
    esac
    xcrun --sdk "$sdk" clang++ -x objective-c++ -std=c++14 -target "$target" -O2 -fno-objc-arc -I "$native" -I "$WORK" -c "$WORK/host.m" -o "$WORK/dotnet-host.o"
    for library in "$native"/libxamarin-dotnet-nativeaot*.a; do
        xcrun libtool -static -o "$WORK/library.a" "$library" "$WORK/dotnet-host.o" 2> /dev/null
        cp "$WORK/library.a" "$library"
        echo "== $library: $(xcrun nm -gUj "$library" 2> /dev/null | grep -c '^_dotnet_host_')"
    done
done
