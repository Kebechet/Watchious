#!/usr/bin/env bash
# Builds the App Store package (.ipa) of a watch app and checks what is in it. It needs no secrets: the signature is ad
# hoc and the provisioning profiles are made here, so the package has everything but Apple's trust. A real one is
# signed the same way, with a certificate and Apple's profiles ("Signing for an Apple Watch" in the README). macOS only:
#
#   .github/scripts/watch-ipa.sh <project> <target framework, such as net10.0> <work folder>
#
#   DOTNET   dotnet to build with (default: dotnet)
set -euo pipefail

if [ $# -ne 3 ]; then
    echo "usage: $0 <project> <target framework> <work folder>" >&2
    exit 2
fi
PROJECT="$1"
FRAMEWORK="$2"
mkdir -p "$3"
WORK="$(cd "$3" && pwd)"
DOTNET="${DOTNET:-dotnet}"
TEAM=WATCHIOUS1

fail() {
    echo "::error::watch ipa: $*" >&2
    exit 1
}
property() {
    "$DOTNET" msbuild "$PROJECT" -nologo "-getProperty:$1" "-p:TargetFramework=$FRAMEWORK-watchos" -p:RuntimeIdentifier=ios-arm64 -p:Configuration=Release
}
value() {
    plutil -extract "$2" raw "$1" 2> /dev/null || true
}

CONTAINER_ID="$(property ApplicationId)"
WATCH_ID="$(property WatchiousBundleIdentifier)"
VERSION="$(property ApplicationDisplayVersion)"
[ -n "$CONTAINER_ID" ] && [ -n "$WATCH_ID" ] || fail "the project names no bundle identifiers."
# Of the app's extension, if it has one: a WatchiousWatchOSExtension item.
EXTENSION_ID="$("$DOTNET" msbuild "$PROJECT" -nologo -t:_WatchiousFindExtensions -getItem:_WatchiousExtension "-p:TargetFramework=$FRAMEWORK-watchos" \
    -p:RuntimeIdentifier=ios-arm64 -p:Configuration=Release \
    | python3 -c 'import json, sys; print("".join(item["BundleIdentifier"] for item in json.load(sys.stdin)["Items"]["_WatchiousExtension"]))')"

"$(dirname "$0")/make-test-signing.sh" "$WORK" "$TEAM" "$CONTAINER_ID" "$WATCH_ID" $EXTENSION_ID

# The iPhone stub's profile for the watch app, which has to stop the build with the reason.
echo "== dotnet build $PROJECT with another app's provisioning profile"
if "$DOTNET" build "$PROJECT" -f "$FRAMEWORK-watchos" -c Release -r ios-arm64 -nologo -p:BuildIpa=true -p:CodesignKey=- \
    "-p:CodesignProvision=$WORK/container.mobileprovision" > "$WORK/build-refused.log" 2>&1; then
    fail "a build with another app's profile succeeded (log: $WORK/build-refused.log)."
fi
refusal="error WATCHIOUS020: .*can't sign $WATCH_ID: 'Watchious test, container' is for $CONTAINER_ID"
grep -q "$refusal" "$WORK/build-refused.log" || { tail -40 "$WORK/build-refused.log"; fail "a build with another app's profile didn't say \"$refusal\"."; }

IPA="$WORK/app.ipa"
echo "== dotnet build $PROJECT -f $FRAMEWORK-watchos -c Release -r ios-arm64 -p:BuildIpa=true"
"$DOTNET" build "$PROJECT" -f "$FRAMEWORK-watchos" -c Release -r ios-arm64 -nologo -p:BuildIpa=true -p:CodesignKey=- \
    "-p:CodesignProvision=$WORK/watch.mobileprovision" "-p:WatchiousContainerProvision=$WORK/container.mobileprovision" \
    ${EXTENSION_ID:+"-p:WatchiousExtensionProvision=$WORK/${EXTENSION_ID##*.}.mobileprovision"} "-p:WatchiousIpaPath=$IPA" > "$WORK/build-ipa.log" 2>&1 \
    || { tail -40 "$WORK/build-ipa.log"; fail "the build failed (log: $WORK/build-ipa.log)."; }
[ -f "$IPA" ] || fail "the build made no $IPA (log: $WORK/build-ipa.log)."

unpacked="$(mktemp -d "$WORK/unpacked.XXXXXX")"
ditto -x -k "$IPA" "$unpacked"
container="$(find "$unpacked/Payload" -maxdepth 1 -name '*.app')"
[ "$(ls "$unpacked" | tr '\n' ' ')" = "Payload Symbols " ] && [ -d "$container" ] || fail "the package isn't one app in Payload and its symbols in Symbols: $(ls "$unpacked")"
watch="$(find "$container/Watch" -maxdepth 1 -name '*.app')"
[ -d "$watch" ] || fail "the iPhone app in the package has no watch app in Watch."

# The iPhone app around the watch app, which only the App Store sees.
plist="$container/Info.plist"
[ "$(value "$plist" CFBundleIdentifier)" = "$CONTAINER_ID" ] && [ "$(value "$plist" ITSWatchOnlyContainer)" = true ] \
    && [ "$(value "$plist" LSApplicationLaunchProhibited)" = true ] \
    || fail "the iPhone app isn't the watch-only container of $CONTAINER_ID: $(plutil -p "$plist")"
lipo "$container/$(value "$plist" CFBundleExecutable)" -verify_arch arm64 || fail "the iPhone app has no arm64 executable."

plist="$watch/Info.plist"
[ "$(value "$plist" CFBundleIdentifier)" = "$WATCH_ID" ] && [ "$(value "$plist" WKApplication)" = true ] \
    && [ "$(value "$plist" CFBundleSupportedPlatforms.0)" = WatchOS ] \
    || fail "the watch app isn't $WATCH_ID for a real Apple Watch: $(plutil -p "$plist")"
[ -n "$(value "$plist" CFBundleLocalizations.0)" ] || fail "the watch app names no languages: $(plutil -p "$plist")"
for key in CFBundleDevelopmentRegion CFBundleLocalizations.0 CFBundleLocalizations.1; do
    [ "$(value "$container/Info.plist" "$key")" = "$(value "$plist" "$key")" ] \
        || fail "the iPhone app has other languages than the watch app: $(plutil -p "$container/Info.plist")"
done
extension=""
if [ -n "$EXTENSION_ID" ]; then
    extension="$(find "$watch/PlugIns" -maxdepth 1 -name '*.appex')"
    [ -d "$extension" ] || fail "the watch app has no extension $EXTENSION_ID in PlugIns."
    [ "$(value "$extension/Info.plist" CFBundleIdentifier)" = "$EXTENSION_ID" ] && [ "$(value "$extension/Info.plist" CFBundlePackageType)" = "XPC!" ] \
        && [ "$(value "$extension/Info.plist" MinimumOSVersion)" = "$(value "$plist" MinimumOSVersion)" ] \
        && [ "$(value "$extension/Info.plist" CFBundleSupportedPlatforms.0)" = WatchOS ] \
        || fail "the extension isn't $EXTENSION_ID for a real Apple Watch: $(plutil -p "$extension/Info.plist")"
fi
# The two programs for the watch.
for app in "$watch" ${extension:+"$extension"}; do
    executable="$app/$(value "$app/Info.plist" CFBundleExecutable)"
    lipo "$executable" -verify_arch arm64 || fail "$app has no arm64 executable."
    # 4 is PLATFORM_WATCHOS (mach-o/loader.h). .NET for iOS makes the code for 2, an iPhone, and retag-macho.py relabels it.
    platforms="$(otool -l "$executable" | awk '/LC_BUILD_VERSION/ { build = 1 } build && $1 == "platform" { print $2; build = 0 }' | sort -u)"
    [ "$platforms" = 4 ] || fail "the executable of $app is for platform $platforms, not for watchOS (4)."
    # What turns the addresses in a crash report into method names: it has to be of this very executable.
    uuid="$(xcrun dwarfdump --uuid "$executable" | awk '{ print $2 }')"
    [ -s "$unpacked/Symbols/$uuid.symbols" ] || fail "the package has no symbols of the executable of $app ($uuid): $(ls "$unpacked/Symbols")"
done
[ -z "$(value "$plist" NSAppTransportSecurity.NSAllowsLocalNetworking)" ] || fail "the Release app allows plain HTTP in the local network."
for file in Assets.car PrivacyInfo.xcprivacy embedded.mobileprovision; do
    [ -f "$watch/$file" ] || fail "the watch app has no $file."
done

for app in "$container" "$watch" ${extension:+"$extension"}; do
    id="$(value "$app/Info.plist" CFBundleIdentifier)"
    [ "$(value "$app/Info.plist" CFBundleShortVersionString)" = "$VERSION" ] || fail "$id isn't version $VERSION."
    codesign --verify --strict "$app" || fail "the signature of $id is broken."
    codesign -d --entitlements - --xml "$app" > "$WORK/$id.entitlements" 2> /dev/null
    [ "$(value "$WORK/$id.entitlements" application-identifier)" = "$TEAM.$id" ] && [ "$(value "$WORK/$id.entitlements" get-task-allow)" = false ] \
        || fail "$id isn't signed for the App Store with its own profile: $(plutil -p "$WORK/$id.entitlements")"
done
if [ -n "$extension" ]; then
    for id in "$WATCH_ID" "$EXTENSION_ID"; do
        [ "$(plutil -extract 'com\.apple\.security\.application-groups.0' raw "$WORK/$id.entitlements" 2> /dev/null)" = "group.$CONTAINER_ID" ] \
            || fail "$id isn't in the App Group that the app shares with its extension: $(plutil -p "$WORK/$id.entitlements")"
    done
fi
echo "== App Store package: $WATCH_ID $VERSION for a real Apple Watch${EXTENSION_ID:+ with its extension $EXTENSION_ID}, in the watch-only container $CONTAINER_ID ($IPA)"
