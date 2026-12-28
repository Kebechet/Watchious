#!/usr/bin/env bash
# Turns the app bundle .NET for iOS created into a watch app: watchOS Info.plist, watch app icon, signature.
# Called by Watchious.Sdk.watchOS.targets, which passes:
#   WATCHIOUS_APP           the .app bundle
#   WATCHIOUS_SDK_NAME      watchos or watchsimulator
#   WATCHIOUS_MIN_OS        minimum watchOS version
#   WATCHIOUS_BUNDLE_ID     the watch app's bundle identifier
#   WATCHIOUS_INFO_PLIST    the app's Info.plist, which write-declarations.py wrote (its keys win)
#   WATCHIOUS_PRIVACY       the app's own Platforms/watchOS/PrivacyInfo.xcprivacy, if any
#   WATCHIOUS_ASSETS        the app's Platforms/watchOS/Assets.xcassets, if any (needs an AppIcon set)
#   WATCHIOUS_WORK_DIR      intermediate directory
#   WATCHIOUS_SIGN_IDENTITY signing identity (name or SHA-1); empty signs ad hoc, which only the simulator accepts
#   WATCHIOUS_PROFILE       provisioning profile (.mobileprovision path) for a real watch
#   WATCHIOUS_ENTITLEMENTS  the app's entitlements plist, if any (on the simulator they are in the executable)
#   WATCHIOUS_COMPANION_ID  the bundle identifier of the iPhone app whose companion this watch app is, if any
#   WATCHIOUS_URL_SCHEME    the scheme of links that open the app, if any, added to those in the app's own Info.plist
#   WATCHIOUS_CONFIGURATION the build configuration (Debug lets the app reach the inspector over plain HTTP)
#   WATCHIOUS_EXTENSIONS    the app's extensions, if any: a file with a line for each, with tabs between the .appex that
#                           build-watch-extension.sh wrote, its bundle identifier and its entitlements
#   WATCHIOUS_SIGNING       what Watchious.Doctor wrote for a real watch, with the extensions' provisioning profiles
set -euo pipefail

APP="${WATCHIOUS_APP%/}"
PLIST="$APP/Info.plist"
WORK="$WATCHIOUS_WORK_DIR"
TOOLS="$(cd "$(dirname "$0")" && pwd)"
mkdir -p "$WORK"

if [ "$WATCHIOUS_SDK_NAME" = "watchsimulator" ]; then
    SUPPORTED_PLATFORM="WatchSimulator"
else
    SUPPORTED_PLATFORM="WatchOS"
fi

# Start from the app's own Info.plist, then add what .NET for iOS generated without overwriting the app's keys. An
# incremental build can leave the bundle's Info.plist as this script wrote it (not newer than the stamp); then .NET for
# iOS's own from an earlier build is used, so that a key removed from the app's Info.plist doesn't stay.
GENERATED="$WORK/Generated-Info.plist"
STAMP="$WORK/Info.plist.stamp"
if [ ! -f "$GENERATED" ] || [ ! -f "$STAMP" ] || [ "$PLIST" -nt "$STAMP" ]; then
    cp "$PLIST" "$GENERATED"
fi
if [ -n "${WATCHIOUS_INFO_PLIST:-}" ] && [ -f "$WATCHIOUS_INFO_PLIST" ]; then
    cp "$WATCHIOUS_INFO_PLIST" "$PLIST"
    plutil -convert xml1 "$PLIST"
    # The path is quoted inside PlistBuddy's command, which splits at spaces.
    /usr/libexec/PlistBuddy -c "Merge '$GENERATED'" "$PLIST" > /dev/null
fi

# Keys that only make sense for an iPhone app.
for key in LSRequiresIPhoneOS UIRequiredDeviceCapabilities UISupportedInterfaceOrientations \
    "UISupportedInterfaceOrientations~ipad" UILaunchScreen UILaunchStoryboardName UIApplicationSceneManifest \
    "CFBundleIcons~ipad"; do
    plutil -remove "$key" "$PLIST" 2>/dev/null || true
done

# The build metadata Xcode writes into every Info.plist it produces; the App Store checks it.
sdk_version="$(xcrun --sdk "$WATCHIOUS_SDK_NAME" --show-sdk-version)"
sdk_build="$(xcrun --sdk "$WATCHIOUS_SDK_NAME" --show-sdk-build-version)"
xcode_version="$(xcodebuild -version | sed -n 's/^Xcode //p')"
xcode_build="$(xcodebuild -version | sed -n 's/^Build version //p')"
IFS=. read -r xcode_major xcode_minor xcode_patch <<< "$xcode_version"
plutil -replace CFBundleIdentifier -string "$WATCHIOUS_BUNDLE_ID" "$PLIST"
plutil -replace MinimumOSVersion -string "$WATCHIOUS_MIN_OS" "$PLIST"
plutil -replace UIDeviceFamily -json '[4]' "$PLIST"
plutil -replace WKApplication -bool YES "$PLIST"
if [ -n "${WATCHIOUS_COMPANION_ID:-}" ]; then
    # WatchConnectivity connects a watch app only with the iPhone app it names; it still runs without it.
    plutil -remove WKWatchOnly "$PLIST" 2>/dev/null || true
    plutil -replace WKCompanionAppBundleIdentifier -string "$WATCHIOUS_COMPANION_ID" "$PLIST"
    plutil -replace WKRunsIndependentlyOfCompanionApp -bool YES "$PLIST"
else
    plutil -replace WKWatchOnly -bool YES "$PLIST"
fi
# HTTPS through the system needs no export documentation. Without the key, App Store Connect asks for every build.
if ! plutil -extract ITSAppUsesNonExemptEncryption raw "$PLIST" > /dev/null 2>&1; then
    plutil -insert ITSAppUsesNonExemptEncryption -bool NO "$PLIST"
fi
if [ -n "${WATCHIOUS_URL_SCHEME:-}" ]; then
    plutil -extract CFBundleURLTypes xml1 -o /dev/null "$PLIST" 2>/dev/null || plutil -insert CFBundleURLTypes -json '[]' "$PLIST"
    plutil -insert CFBundleURLTypes.0 -json "{\"CFBundleURLName\":\"$WATCHIOUS_BUNDLE_ID\",\"CFBundleURLSchemes\":[\"$WATCHIOUS_URL_SCHEME\"]}" "$PLIST"
fi
plutil -replace CFBundleSupportedPlatforms -json "[\"$SUPPORTED_PLATFORM\"]" "$PLIST"
plutil -replace DTPlatformName -string "$WATCHIOUS_SDK_NAME" "$PLIST"
plutil -replace DTPlatformVersion -string "$sdk_version" "$PLIST"
plutil -replace DTPlatformBuild -string "$sdk_build" "$PLIST"
plutil -replace DTSDKName -string "$WATCHIOUS_SDK_NAME$sdk_version" "$PLIST"
plutil -replace DTSDKBuild -string "$sdk_build" "$PLIST"
plutil -replace DTXcode -string "$xcode_major${xcode_minor:-0}${xcode_patch:-0}" "$PLIST"
plutil -replace DTXcodeBuild -string "$xcode_build" "$PLIST"
plutil -replace DTCompiler -string "com.apple.compilers.llvm.clang.1_0" "$PLIST"
plutil -replace BuildMachineOSBuild -string "$(sw_vers -buildVersion)" "$PLIST"

if [ -n "${WATCHIOUS_ASSETS:-}" ] && [ -d "$WATCHIOUS_ASSETS" ]; then
    xcrun actool "$WATCHIOUS_ASSETS" --compile "$APP" --platform "$WATCHIOUS_SDK_NAME" --target-device watch \
        --minimum-deployment-target "$WATCHIOUS_MIN_OS" --app-icon AppIcon --output-partial-info-plist "$WORK/icon.plist" \
        --output-format human-readable-text --errors --warnings > "$WORK/actool.log" || { cat "$WORK/actool.log"; exit 1; }
    /usr/libexec/PlistBuddy -c "Merge '$WORK/icon.plist'" "$PLIST" > /dev/null
fi
# A Debug build mirrors itself to the Watchious inspector on the developer's computer, over plain HTTP on the local
# network, which App Transport Security otherwise refuses. An app that already allows arbitrary loads needs nothing more,
# and NSAllowsLocalNetworking would switch that off: ATS ignores NSAllowsArbitraryLoads when it is present.
if [ "$(printf '%s' "${WATCHIOUS_CONFIGURATION:-}" | tr '[:upper:]' '[:lower:]')" = "debug" ]; then
    if [ "$(plutil -extract NSAppTransportSecurity.NSAllowsArbitraryLoads raw "$PLIST" 2>/dev/null || true)" != "true" ]; then
        plutil -insert NSAppTransportSecurity -json '{}' "$PLIST" 2>/dev/null || true
        plutil -replace NSAppTransportSecurity.NSAllowsLocalNetworking -bool YES "$PLIST"
    fi
    plutil -insert NSLocalNetworkUsageDescription -string "Debug builds mirror the app to the Watchious inspector on your computer." "$PLIST" 2>/dev/null || true
fi
plutil -convert binary1 "$PLIST"
touch "$STAMP"

# App Store Connect refuses an app that doesn't say why it uses some of Apple's APIs, and .NET uses them itself.
python3 "$TOOLS/merge-privacy-manifest.py" "$TOOLS/PrivacyInfo.xcprivacy" "$APP/PrivacyInfo.xcprivacy" \
    ${WATCHIOUS_PRIVACY:+"$WATCHIOUS_PRIVACY"}

# What Siri and the Shortcuts app read of the app's App Intents (link-watch-app.sh).
rm -rf "$APP/Metadata.appintents"
if [ -d "$WORK/host/app-intents/Metadata.appintents" ]; then
    ditto "$WORK/host/app-intents/Metadata.appintents" "$APP/Metadata.appintents"
fi

# Signs a bundle: ad hoc for the simulator, and for a real watch with only the entitlements the app needs, with the values its
# profile grants: a development profile allows debugging (get-task-allow), an App Store profile marks the build for TestFlight
# (beta-reports-active). The profile also allows a wildcard keychain group, which the app must not claim unless it shares keychain
# items.
sign_bundle() {
    local bundle="$1" bundle_id="$2" profile="$3" entitlements="$4" work="$5" advice="$6"
    if [ -z "$profile" ]; then
        if [ "$WATCHIOUS_SDK_NAME" != "watchsimulator" ]; then
            echo "A real watch needs a signing identity and a provisioning profile for $bundle_id: set CodesignKey and CodesignProvision." >&2
            exit 2
        fi
        codesign --force --sign - --timestamp=none "$bundle"
        return
    fi

    local application_identifier team_identifier app_id_prefix profile_app_id profile_fits get_task_allow beta_reports_entry aps_environment signing
    mkdir -p "$work"
    cp "$profile" "$bundle/embedded.mobileprovision"
    security cms -D -i "$profile" > "$work/profile.plist"
    application_identifier="$(plutil -extract Entitlements.application-identifier raw "$work/profile.plist")"
    team_identifier="$(plutil -extract TeamIdentifier.0 raw "$work/profile.plist")"
    # The application identifier starts with the App ID prefix, which is the Team ID except for an App ID registered under
    # a legacy prefix.
    app_id_prefix="$(plutil -extract ApplicationIdentifierPrefix.0 raw "$work/profile.plist" 2> /dev/null || echo "$team_identifier")"
    # Another app's profile signs without complaint, and the watch then refuses the install with an error that names
    # neither the profile nor the bundle identifier. A wildcard profile (PREFIX.prefix.*) covers every bundle identifier
    # under its prefix, and the signature then names this one.
    profile_app_id="${application_identifier#"$app_id_prefix".}"
    profile_fits=""
    case "$profile_app_id" in
        *\*) [[ "$bundle_id" == "${profile_app_id%\*}"* ]] && profile_fits=1 ;;
        *) [ "$profile_app_id" = "$bundle_id" ] && profile_fits=1 ;;
    esac
    if [ -z "$profile_fits" ]; then
        echo "complete-watch-app.sh : error WATCHIOUS020: The provisioning profile $profile is for $profile_app_id, not for $advice" >&2
        exit 2
    fi
    if [[ "$profile_app_id" == *\* ]]; then
        application_identifier="$app_id_prefix.$bundle_id"
    fi
    get_task_allow="$(plutil -extract Entitlements.get-task-allow raw "$work/profile.plist")"
    beta_reports_entry=""
    if [ "$(plutil -extract Entitlements.beta-reports-active raw "$work/profile.plist" 2>/dev/null || true)" = "true" ]; then
        beta_reports_entry=$'    <key>beta-reports-active</key>\n    <true/>'
    fi
    cat > "$work/app.entitlements" <<EOF
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
    <key>application-identifier</key>
    <string>$application_identifier</string>
$beta_reports_entry
    <key>com.apple.developer.team-identifier</key>
    <string>$team_identifier</string>
    <key>get-task-allow</key>
    <$get_task_allow/>
</dict>
</plist>
EOF
    # The app's own entitlements (HealthKit, app groups...). Merge keeps the keys above, which the profile decides.
    if [ -n "$entitlements" ]; then
        /usr/libexec/PlistBuddy -c "Merge '$entitlements'" "$work/app.entitlements" > /dev/null
        # A development profile stands for the sandbox of the push notifications and an App Store profile for production. The
        # signature has to say the same.
        aps_environment="$(plutil -extract Entitlements.aps-environment raw "$work/profile.plist" 2>/dev/null || true)"
        if [ -n "$aps_environment" ] && plutil -extract aps-environment raw "$work/app.entitlements" > /dev/null 2>&1; then
            plutil -replace aps-environment -string "$aps_environment" "$work/app.entitlements"
        fi
    fi
    if ! signing="$(codesign --force --sign "${WATCHIOUS_SIGN_IDENTITY:?CodesignKey is required with CodesignProvision}" \
        --entitlements "$work/app.entitlements" --generate-entitlement-der "$bundle" 2>&1)"; then
        printf '%s\n' "$signing" >&2
        if [[ "$signing" == *errSecInternalComponent* ]]; then
            echo "complete-watch-app.sh : error WATCHIOUS020: The Mac's keychain, which has the certificate's private key, is locked, as it is for a login over ssh. Unlock it in the build's own login: put 'security unlock-keychain' into a script on the Mac, and set WatchiousRemoteBeforeBuild to the command that runs it." >&2
        fi
        exit 1
    fi
}

# The extensions, before the app, whose signature seals them. The App Store refuses one with another version than the app's.
rm -rf "$APP/PlugIns" "$(dirname "$APP")"/*.appex.dSYM
if [ -n "${WATCHIOUS_EXTENSIONS:-}" ]; then
    mkdir -p "$APP/PlugIns"
    while IFS=$'\t' read -r built extension_id extension_entitlements || [ -n "$built" ]; do
        extension="$APP/PlugIns/$(basename "$built")"
        ditto "$built" "$extension"
        if [ -d "$built.dSYM" ]; then
            ditto "$built.dSYM" "$(dirname "$APP")/$(basename "$built").dSYM"
        fi
        for key in CFBundleShortVersionString CFBundleVersion MinimumOSVersion DTPlatformName DTPlatformVersion DTPlatformBuild DTSDKName \
            DTSDKBuild DTXcode DTXcodeBuild DTCompiler BuildMachineOSBuild; do
            plutil -replace "$key" -string "$(plutil -extract "$key" raw "$PLIST")" "$extension/Info.plist"
        done
        for key in UIDeviceFamily CFBundleSupportedPlatforms; do
            plutil -replace "$key" -json "$(plutil -extract "$key" json -o - "$PLIST")" "$extension/Info.plist"
        done
        # Its dates and numbers look like the app's in the same languages, unless its own Info.plist names others.
        if ! plutil -extract CFBundleLocalizations json -o /dev/null "$extension/Info.plist" 2> /dev/null; then
            if languages="$(plutil -extract CFBundleLocalizations json -o - "$PLIST" 2> /dev/null)"; then
                plutil -insert CFBundleLocalizations -json "$languages" "$extension/Info.plist"
            fi
        fi
        plutil -insert CFBundleDevelopmentRegion -string "$(plutil -extract CFBundleDevelopmentRegion raw "$PLIST")" "$extension/Info.plist" 2> /dev/null || true
        plutil -convert binary1 "$extension/Info.plist"
        extension_profile=""
        if [ -n "${WATCHIOUS_SIGNING:-}" ]; then
            extension_profile="$(awk -F '\t' -v key="extension-profile=$extension_id" '$1 == key { print $2 }' "$WATCHIOUS_SIGNING")"
        fi
        sign_bundle "$extension" "$extension_id" "$extension_profile" "$extension_entitlements" "$WORK/extensions/$extension_id" \
            "the extension's bundle identifier $extension_id: set the CodesignProvision of the WatchiousWatchOSExtension to its profile."
    done < "$WATCHIOUS_EXTENSIONS"
fi

sign_bundle "$APP" "$WATCHIOUS_BUNDLE_ID" "${WATCHIOUS_PROFILE:-}" "${WATCHIOUS_ENTITLEMENTS:-}" "$WORK" \
    "the watch app's bundle identifier $WATCHIOUS_BUNDLE_ID: set CodesignProvision to the watch app's profile, or the watch app's bundle identifier to the profile's (WatchiousBundleIdentifier, by default <ApplicationId>.watchkitapp)."
