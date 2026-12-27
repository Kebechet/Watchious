#!/usr/bin/env bash
# Builds the App Store package (.ipa) of an iPhone app with its watch app inside, from samples/Watchious.Samples.Phone, the way a
# release does it, and checks what is in it. The certificate and the provisioning profiles are made here, so the package has
# everything but Apple's trust. For CI's macOS machines only, as the build takes just a certificate from a keychain that the Mac
# trusts:
#
#   .github/scripts/companion-ipa.sh <work folder>
#
#   DOTNET   dotnet to build with, with the maui-ios and maui-android workloads (default: dotnet)
set -euo pipefail

if [ $# -ne 1 ]; then
    echo "usage: $0 <work folder>" >&2
    exit 2
fi
mkdir -p "$1"
WORK="$(cd "$1" && pwd)"
DOTNET="${DOTNET:-dotnet}"
PROJECT=samples/Watchious.Samples.Phone/Watchious.Samples.Phone.csproj
WATCH_PROJECT=samples/Watchious.Samples.Counter.App/Watchious.Samples.Counter.App.csproj
TEAM=WATCHIOUS1

fail() {
    echo "::error::companion ipa: $*" >&2
    exit 1
}
[ "${CI:-}" = true ] || fail "it would change this Mac's keychains and trusted certificates. It is for CI."

property() {
    "$DOTNET" msbuild "$1" -nologo "-getProperty:$2" "${@:3}"
}
value() {
    plutil -extract "$2" raw "$1" 2> /dev/null || true
}

PHONE_ID="$(property "$PROJECT" ApplicationId -p:TargetFramework=net10.0-ios)"
VERSION="$(property "$PROJECT" ApplicationDisplayVersion -p:TargetFramework=net10.0-ios)"
BUILD="$(property "$PROJECT" ApplicationVersion -p:TargetFramework=net10.0-ios)"
WATCH_ID="$(property "$WATCH_PROJECT" WatchiousBundleIdentifier -p:TargetFramework=net10.0-watchos)"
[ -n "$PHONE_ID" ] && [ -n "$VERSION" ] && [ -n "$BUILD" ] && [ -n "$WATCH_ID" ] || fail "the projects name no bundle identifiers or versions."
[ "$BUILD" != "$(property "$WATCH_PROJECT" ApplicationVersion -p:TargetFramework=net10.0-watchos)" ] \
    || fail "both projects have the version $BUILD, so this can't tell whether the watch app gets the iPhone app's."

"$(dirname "$0")/make-test-signing.sh" "$WORK" "$TEAM" "$PHONE_ID" "$WATCH_ID" "$WATCH_ID.Widgets" "$WATCH_ID.Complications"
profiles="$HOME/Library/Developer/Xcode/UserData/Provisioning Profiles"
mkdir -p "$profiles"
for profile in container watch Widgets Complications; do
    cp "$WORK/$profile.mobileprovision" "$profiles/$(value "$WORK/$profile.plist" UUID).mobileprovision"
done
keychain="$WORK/signing.keychain-db"
security create-keychain -p test "$keychain"
security set-keychain-settings -lut 21600 "$keychain"
security unlock-keychain -p test "$keychain"
security import "$WORK/certificate.p12" -f pkcs12 -k "$keychain" -P test -T /usr/bin/codesign
security set-key-partition-list -S apple-tool:,apple: -s -k test "$keychain" > /dev/null
security list-keychains -d user -s "$keychain" login.keychain-db
sudo security add-trusted-cert -d -r trustRoot -p codeSign -k /Library/Keychains/System.keychain "$WORK/certificate.pem"

# The profiles of the watch app and of its extensions aren't named: the build finds those of the same kind.
IPA="$WORK/app.ipa"
echo "== dotnet publish $PROJECT -f net10.0-ios -c Release -r ios-arm64 -p:ArchiveOnBuild=true"
"$DOTNET" publish "$PROJECT" -f net10.0-ios -c Release -r ios-arm64 -nologo -p:ArchiveOnBuild=true \
    "-p:CodesignKey=Apple Distribution: Watchious test ($TEAM)" "-p:CodesignProvision=$(value "$WORK/container.plist" UUID)" \
    "-p:IpaPackagePath=$IPA" > "$WORK/build.log" 2>&1 \
    || { grep -E "error|warning WATCHIOUS" "$WORK/build.log" | sort -u | head -20; tail -40 "$WORK/build.log"; fail "the build failed (log: $WORK/build.log)."; }
[ -f "$IPA" ] || { tail -40 "$WORK/build.log"; fail "the build made no $IPA (log: $WORK/build.log)."; }
others="$(find "$(dirname "$WATCH_PROJECT")/bin" -name '*.ipa')"
[ -z "$others" ] || fail "the build also packed the watch app on its own: $others"

unpacked="$(mktemp -d "$WORK/unpacked.XXXXXX")"
ditto -x -k "$IPA" "$unpacked"
phone="$(find "$unpacked/Payload" -maxdepth 1 -name '*.app')"
[ -d "$phone" ] || fail "the package isn't one app in Payload: $(ls "$unpacked")"
watch="$(find "$phone/Watch" -maxdepth 1 -name '*.app')"
[ -d "$watch" ] || fail "the iPhone app has no watch app in Watch."

[ "$(value "$phone/Info.plist" CFBundleIdentifier)" = "$PHONE_ID" ] && [ -z "$(value "$phone/Info.plist" ITSWatchOnlyContainer)" ] \
    || fail "the package's iPhone app isn't the sample, $PHONE_ID: $(plutil -p "$phone/Info.plist")"
[ "$(value "$watch/Info.plist" CFBundleIdentifier)" = "$WATCH_ID" ] && [[ "$WATCH_ID" == "$PHONE_ID".* ]] \
    || fail "the watch app isn't $WATCH_ID, under the iPhone app's $PHONE_ID: $(plutil -p "$watch/Info.plist")"
[ "$(value "$watch/Info.plist" WKCompanionAppBundleIdentifier)" = "$PHONE_ID" ] && [ -z "$(value "$watch/Info.plist" WKWatchOnly)" ] \
    && [ "$(value "$watch/Info.plist" CFBundleSupportedPlatforms.0)" = WatchOS ] \
    || fail "the watch app isn't the companion of $PHONE_ID for a real Apple Watch: $(plutil -p "$watch/Info.plist")"

for app in "$phone" "$watch" "$watch/PlugIns/Widgets.appex" "$watch/PlugIns/Complications.appex"; do
    plist="$app/Info.plist"
    id="$(value "$plist" CFBundleIdentifier)"
    [ "$(value "$plist" CFBundleShortVersionString) ($(value "$plist" CFBundleVersion))" = "$VERSION ($BUILD)" ] \
        || fail "$id has another version than $VERSION ($BUILD): $(plutil -p "$plist")"
    codesign --verify --strict "$app" || fail "the signature of $id is broken."
    [ -f "$app/embedded.mobileprovision" ] || fail "$id has no provisioning profile."
    codesign -d --entitlements - --xml "$app" > "$WORK/$id.entitlements" 2> /dev/null
    [ "$(value "$WORK/$id.entitlements" application-identifier)" = "$TEAM.$id" ] && [ "$(value "$WORK/$id.entitlements" get-task-allow)" != true ] \
        || fail "$id isn't signed for the App Store with its own profile: $(plutil -p "$WORK/$id.entitlements")"
    # What turns the addresses in a crash report into method names: it has to be of this very executable.
    uuid="$(xcrun dwarfdump --uuid "$app/$(value "$plist" CFBundleExecutable)" | awk '{ print $2 }')"
    [ -s "$unpacked/Symbols/$uuid.symbols" ] || fail "the package has no symbols of $id ($uuid): $(ls "$unpacked/Symbols" 2>&1)"
done
echo "== App Store package: $PHONE_ID $VERSION ($BUILD) with its companion $WATCH_ID, its extensions and the symbols of all four ($IPA)"
