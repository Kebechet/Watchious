#!/usr/bin/env bash
# Lets Xcode make what a real Apple Watch needs to install an app: the App ID with the app's capabilities, the watch's
# registration, a development certificate and a provisioning profile. Xcode does that while it builds an app with automatic
# signing, so this builds an empty watch app with the same bundle identifier and entitlements. Xcode installs the profile
# where describe-signing.py finds it. Called by Watchious.Doctor (Signing/SigningCommand.cs) with WatchiousAutomaticProvisioning:
#
#   create-provisioning-profile.sh <work folder> <bundle identifier> <team> <minimum watchOS> <entitlements or ""> <watch UDID or "">
#                                  [<App Store Connect key file> <key id> <issuer id>]
set -euo pipefail

WORK="$1/provisioning"
BUNDLE_ID="$2"
TEAM="$3"
MIN_OS="$4"
ENTITLEMENTS="$5"
WATCH="$6"
mkdir -p "$WORK/App.xcodeproj"
cd "$WORK"

cat > App.swift <<'EOF'
import SwiftUI

@main
struct ProvisioningApp: App {
    var body: some Scene { WindowGroup { Text(verbatim: "") } }
}
EOF
entitlements_setting=""
if [ -n "$ENTITLEMENTS" ]; then
    cp "$ENTITLEMENTS" App.entitlements
    entitlements_setting='CODE_SIGN_ENTITLEMENTS = App.entitlements;'
fi

cat > App.xcodeproj/project.pbxproj <<EOF
// !\$*UTF8*\$!
{
    archiveVersion = 1;
    objectVersion = 56;
    objects = {
        000000000000000000000001 = {
            isa = PBXProject;
            attributes = { TargetAttributes = { 000000000000000000000002 = { ProvisioningStyle = Automatic; }; }; };
            buildConfigurationList = 000000000000000000000003;
            compatibilityVersion = "Xcode 14.0";
            mainGroup = 000000000000000000000004;
            targets = (000000000000000000000002);
        };
        000000000000000000000002 = {
            isa = PBXNativeTarget;
            buildConfigurationList = 000000000000000000000005;
            buildPhases = (000000000000000000000006);
            dependencies = ();
            name = App;
            productName = App;
            productReference = 000000000000000000000007;
            productType = "com.apple.product-type.application";
        };
        000000000000000000000003 = {
            isa = XCConfigurationList;
            buildConfigurations = (000000000000000000000008);
            defaultConfigurationName = Debug;
        };
        000000000000000000000004 = { isa = PBXGroup; children = (00000000000000000000000A, 000000000000000000000007); sourceTree = "<group>"; };
        000000000000000000000005 = {
            isa = XCConfigurationList;
            buildConfigurations = (000000000000000000000009);
            defaultConfigurationName = Debug;
        };
        000000000000000000000006 = { isa = PBXSourcesBuildPhase; files = (00000000000000000000000B); };
        000000000000000000000007 = { isa = PBXFileReference; explicitFileType = wrapper.application; path = App.app; sourceTree = BUILT_PRODUCTS_DIR; };
        000000000000000000000008 = { isa = XCBuildConfiguration; name = Debug; buildSettings = { SDKROOT = watchos; }; };
        000000000000000000000009 = {
            isa = XCBuildConfiguration;
            name = Debug;
            buildSettings = {
                CODE_SIGN_STYLE = Automatic;
                $entitlements_setting
                CURRENT_PROJECT_VERSION = 1;
                DEVELOPMENT_TEAM = "$TEAM";
                GENERATE_INFOPLIST_FILE = YES;
                INFOPLIST_KEY_WKWatchOnly = YES;
                MARKETING_VERSION = 1.0;
                PRODUCT_BUNDLE_IDENTIFIER = "$BUNDLE_ID";
                PRODUCT_NAME = App;
                SWIFT_VERSION = 5.0;
                TARGETED_DEVICE_FAMILY = 4;
                WATCHOS_DEPLOYMENT_TARGET = $MIN_OS;
            };
        };
        00000000000000000000000A = { isa = PBXFileReference; lastKnownFileType = sourcecode.swift; path = App.swift; sourceTree = "<group>"; };
        00000000000000000000000B = { isa = PBXBuildFile; fileRef = 00000000000000000000000A; };
    };
    rootObject = 000000000000000000000001;
}
EOF

authentication=()
if [ $# -ge 9 ]; then
    authentication=(-authenticationKeyPath "$7" -authenticationKeyID "$8" -authenticationKeyIssuerID "$9")
fi
build_for() {
    xcodebuild build -project App.xcodeproj -scheme App -configuration Debug -destination "$1" \
        -derivedDataPath DerivedData -allowProvisioningUpdates -allowProvisioningDeviceRegistration \
        ${authentication[@]+"${authentication[@]}"} 2>&1
}
# Only a build for the watch itself registers it, and Xcode builds for one only while it reaches it. A new profile has every
# watch of the team that is registered already, so without the watch it can still be the right one.
if [ -n "$WATCH" ]; then
    output="$(build_for "platform=watchOS,id=$WATCH")" && exit 0
    if [[ "$output" != *"Unable to find a destination"* ]]; then
        printf '%s\n' "$output"
        exit 1
    fi
    echo "error: Xcode can't reach the watch $WATCH, so it couldn't register it: wake the watch, keep it unlocked and on the Mac's Wi-Fi, and try again."
fi
build_for "generic/platform=watchOS"
