#!/usr/bin/env bash
# Makes what signs an App Store package of a watch app: a certificate and the provisioning profiles of the watch app and of the
# iPhone app around it. Everything is like Apple's but for the trust, so a build takes them and the App Store doesn't.
#
#   .github/scripts/make-test-signing.sh <folder> <team id> <iPhone app's bundle id> <watch app's bundle id> [<extension's bundle id>]
#
# It writes certificate.pem, key.pem, certificate.p12 (password: test), and watch.mobileprovision, container.mobileprovision and, for an
# extension of the watch app, extension.mobileprovision, whose content is also in watch.plist, container.plist and extension.plist.
set -euo pipefail

if [ $# -ne 4 ] && [ $# -ne 5 ]; then
    echo "usage: $0 <folder> <team id> <iPhone app's bundle id> <watch app's bundle id> [<extension's bundle id>]" >&2
    exit 2
fi
FOLDER="$1"
TEAM="$2"
GROUP="group.$3"

openssl req -x509 -newkey rsa:2048 -nodes -days 2 -subj "/CN=Apple Distribution: Watchious test ($TEAM)/OU=$TEAM" \
    -addext "keyUsage=critical,digitalSignature" -addext "extendedKeyUsage=critical,codeSigning" \
    -keyout "$FOLDER/key.pem" -out "$FOLDER/certificate.pem" 2> /dev/null
# macOS's keychain only reads the old algorithms.
openssl pkcs12 -export -inkey "$FOLDER/key.pem" -in "$FOLDER/certificate.pem" -name "Watchious test" -passout pass:test \
    -keypbe PBE-SHA1-3DES -certpbe PBE-SHA1-3DES -macalg sha1 -out "$FOLDER/certificate.p12"

# A profile is a property list in a signed message, whose signature only a watch and the App Store check.
# HealthKit and the App Group: the build refuses a profile without them for package-smoke.sh's app and the Counter sample, which declare
# the entitlements.
# UUID, Platform and the dates: .NET for iOS looks for the iPhone app's profile by them.
created="$(date -u +%Y-%m-%dT%H:%M:%SZ)"
expires="$(date -u -v+2d +%Y-%m-%dT%H:%M:%SZ 2> /dev/null || date -u -d '+2 days' +%Y-%m-%dT%H:%M:%SZ)"
make_profile() {
    local uuid
    uuid="$(openssl rand -hex 16 | sed -E 's/(.{8})(.{4})(.{4})(.{4})/\1-\2-\3-\4-/')"
    cat > "$FOLDER/$1.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
    <key>Name</key><string>Watchious test, $1</string>
    <key>UUID</key><string>$uuid</string>
    <key>Platform</key><array><string>iOS</string></array>
    <key>CreationDate</key><date>$created</date>
    <key>ExpirationDate</key><date>$expires</date>
    <key>ApplicationIdentifierPrefix</key><array><string>$TEAM</string></array>
    <key>TeamIdentifier</key><array><string>$TEAM</string></array>
    <key>DeveloperCertificates</key><array><data>$(openssl x509 -in "$FOLDER/certificate.pem" -outform DER | openssl base64 -A)</data></array>
    <key>Entitlements</key>
    <dict>
        <key>application-identifier</key><string>$TEAM.$2</string>
        <key>beta-reports-active</key><true/>
        <key>com.apple.developer.healthkit</key><true/>
        <key>com.apple.developer.healthkit.background-delivery</key><true/>
        <key>com.apple.developer.team-identifier</key><string>$TEAM</string>
        <key>com.apple.security.application-groups</key><array><string>$GROUP</string></array>
        <key>get-task-allow</key><false/>
    </dict>
</dict>
</plist>
PLIST
    openssl cms -sign -nodetach -binary -outform DER -signer "$FOLDER/certificate.pem" -inkey "$FOLDER/key.pem" \
        -in "$FOLDER/$1.plist" -out "$FOLDER/$1.mobileprovision"
}
make_profile container "$3"
make_profile watch "$4"
[ -z "${5:-}" ] || make_profile extension "$5"
