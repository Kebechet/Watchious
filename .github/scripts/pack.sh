#!/usr/bin/env bash
# Packs all Watchious packages (Kebechet.Watchious.*) at one version: first the Wear OS libraries with Gradle,
# whose AARs, POMs and binding jars Kebechet.Watchious.Hosts.WearOS, .Health and .Messaging build from, and the Wear OS
# live host, which Kebechet.Watchious.Sdk ships (an R8 release APK, signed with the repository's live key), then each
# packable project with dotnet pack. The one way to pack, for developers and CI alike. Runs in bash on Linux and macOS
# and in Git Bash on Windows:
#
#   .github/scripts/pack.sh <version> [output folder, default artifacts/packages]
#
#   DOTNET        dotnet to pack with (default: dotnet)
#   JAVA_HOME     the JDK Gradle runs on: 17 or later. .NET 10 for Android takes 17 to 21, so one of those does for both. On
#                 Windows, for example "/c/Program Files/Android/openjdk/jdk-21.0.8".
#   JavaSdkDirectory
#                 the JDK of the .NET builds, when JAVA_HOME is a newer one
#   ANDROID_HOME  the Android SDK, with platforms 36 and 37.0, unless platforms/WearOS/local.properties sets sdk.dir.
#                 ⚠️ Platform 37.0 has to come from Android Studio or sdkmanager. Gradle can't read the package.xml of one
#                 that .NET's InstallAndroidDependencies target installed ("Unable to create an instance of ...TypeDetails").
#
# The version goes in as -p:Version, so the assemblies carry it too. It also becomes PackageVersion, which the SDK writes
# into its build/Watchious.Sdk.Version.props for the packages it references and the template into its template.json for
# the SDK the app names. --version-suffix is ignored, because Directory.Build.props sets Version itself.
set -euo pipefail

if [ $# -lt 1 ] || [ $# -gt 2 ]; then
    echo "usage: $0 <version> [output folder]" >&2
    exit 2
fi
VERSION="$1"
# The version as NuGet writes it into file names (normalized, no build metadata), so the packages can be found by it.
if ! [[ "$VERSION" =~ ^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)(-[0-9A-Za-z.-]+)?$ ]]; then
    echo "::error::pack: '$VERSION' is not a version like 1.2.3 or 1.2.3-preview.1." >&2
    exit 2
fi
DOTNET="${DOTNET:-dotnet}"
# dotnet is a Windows program in Git Bash, so it gets the Windows form of the paths (pwd -W exists only there), which
# Git Bash itself accepts too. Its argument conversion would do the same, but MSYS_NO_PATHCONV=1 turns that off.
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && { pwd -W 2> /dev/null || pwd; })"
OUT="${2:-$ROOT/artifacts/packages}"
mkdir -p "$OUT"
if pwd -W > /dev/null 2>&1; then
    OUT="$(cd "$OUT" && pwd -W)"
else
    OUT="$(cd "$OUT" && pwd)"
fi

PROJECTS=(Core Controls Essentials Preview Hosts.watchOS Hosts.WearOS Messaging Health Push Glance ActivityRecognition Maps Bluetooth Garmin Audio Media FoundationModels InAppBilling Authentication AppIntents Controls.Maps Testing Sdk Templates)

# The list must match the projects that opt in to packing: a new packable project left out of it would not ship with
# the others, and nothing after this would notice, since only the listed projects are packed.
packable=()
for csproj in "$ROOT"/src/*/*.csproj; do
    grep -q '<IsPackable>true</IsPackable>' "$csproj" || continue
    name="$(basename "$csproj" .csproj)"
    packable+=("${name#Watchious.}")
done
if [ "$(printf '%s\n' "${packable[@]}" | sort)" != "$(printf '%s\n' "${PROJECTS[@]}" | sort)" ]; then
    echo "::error::pack: the packable projects in src/ (${packable[*]}) aren't the ones this script packs (${PROJECTS[*]})." >&2
    exit 1
fi

echo "== Gradle: the Wear OS libraries and live host"
# The live host carries the version as its versionName (adb shell dumpsys package com.kebechet.watchious.live).
(cd "$ROOT/platforms/WearOS" && ./gradlew --console=plain :host:assembleRelease :messaging:assembleRelease :health:assembleRelease \
    :glance:assembleRelease :maps:assembleRelease :media:assembleRelease :live:assembleRelease "-PwatchiousVersion=$VERSION")

# The image tool that Kebechet.Watchious.Sdk carries (Watchious.Sdk.csproj packs it from there). A fresh folder, so a
# file an earlier version had doesn't ship.
echo "== dotnet publish Watchious.Images, the SDK's image tool"
rm -rf "$ROOT/artifacts/imagetool"
"$DOTNET" publish "$ROOT/src/Watchious.Images/Watchious.Images.csproj" -c Release -o "$ROOT/artifacts/imagetool" -nologo

echo "== dotnet publish Watchious.Doctor, the SDK's environment check"
rm -rf "$ROOT/artifacts/doctor"
"$DOTNET" publish "$ROOT/src/Watchious.Doctor/Watchious.Doctor.csproj" -c Release -o "$ROOT/artifacts/doctor" -nologo

echo "== dotnet publish Watchious.Screenshots, which takes the pictures for the stores"
rm -rf "$ROOT/artifacts/screenshottool"
"$DOTNET" publish "$ROOT/src/Watchious.Screenshots/Watchious.Screenshots.csproj" -c Release -o "$ROOT/artifacts/screenshottool" -nologo

for project in "${PROJECTS[@]}"; do
    echo "== dotnet pack Watchious.$project $VERSION"
    "$DOTNET" pack "$ROOT/src/Watchious.$project/Watchious.$project.csproj" -c Release "-p:Version=$VERSION" -o "$OUT" -nologo
done

# Exactly the packages of PROJECTS, each under its Kebechet.Watchious.* id: a package missing, or one more (a stray package of
# this version in the folder), fails the run.
missing=()
for project in "${PROJECTS[@]}"; do
    [ -f "$OUT/Kebechet.Watchious.$project.$VERSION.nupkg" ] || missing+=("Kebechet.Watchious.$project.$VERSION.nupkg")
done
if [ ${#missing[@]} -gt 0 ]; then
    echo "::error::pack: missing in $OUT: ${missing[*]}" >&2
    exit 1
fi
packed=("$OUT"/Kebechet.Watchious.*."$VERSION".nupkg)
if [ ${#packed[@]} -ne ${#PROJECTS[@]} ]; then
    echo "::error::pack: expected ${#PROJECTS[@]} Kebechet.Watchious.*.$VERSION.nupkg in $OUT, found ${#packed[@]}:" >&2
    printf '  %s\n' "${packed[@]##*/}" >&2
    exit 1
fi
echo "== Packed ${#packed[@]} packages, version $VERSION, into $OUT:"
printf '  %s\n' "${packed[@]##*/}"
