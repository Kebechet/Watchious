#!/usr/bin/env bash
# Prints what a Mac has for watchOS builds, as key=value lines (dotnet build -t:WatchiousDoctor, which judges them in
# Watchious.Doctor's MacChecks). Runs on the Mac itself or over ssh, on bash's input, after lines that set:
#   WATCHIOUS_DOTNET       the dotnet to use; empty takes the one a remote build takes
#   WATCHIOUS_FRAMEWORK    the app's .NET (net10.0)
#   WATCHIOUS_GLOBAL_JSON  the global.json that applies to the app, if any
#   WATCHIOUS_ANDROID      true when the app also targets Wear OS, whose workload the restore needs
#   WATCHIOUS_SIGNING      true for a real Apple Watch
set -u

# One line per value. A command's own input is /dev/null, as the rest of this script may be on bash's.
emit() {
    printf '%s=%s\n' "$1" "$(printf '%s' "$2" | tr '\r\n' '  ')"
}

folder="$(mktemp -d)"
trap 'rm -rf "$folder"' EXIT
cd "$folder" || exit 1
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_CLI_UI_LANGUAGE=en

emit macos "$(sw_vers -productVersion)"

dotnet_path="${WATCHIOUS_DOTNET/#\~\//$HOME/}"
if [ -z "$dotnet_path" ]; then
    for candidate in ~/.dotnet/dotnet /usr/local/share/dotnet/dotnet "$(command -v dotnet)"; do
        if [ -x "$candidate" ]; then
            dotnet_path="$candidate"
            break
        fi
    done
fi
if [ -n "$dotnet_path" ] && [ -x "$dotnet_path" ]; then
    emit dotnet "$dotnet_path"
    [ -z "$WATCHIOUS_GLOBAL_JSON" ] || printf '%s' "$WATCHIOUS_GLOBAL_JSON" > global.json
    if sdk="$("$dotnet_path" --version 2> error.txt < /dev/null)"; then
        emit sdk "$sdk"
        emit workload-set "$("$dotnet_path" workload --version 2> /dev/null < /dev/null)"
        # What .NET for iOS would build the app with. The app itself may not be on this Mac.
        probe() {
            printf '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>%s</TargetFramework><OutputType>Exe</OutputType></PropertyGroup></Project>' "$2" > probe.csproj
            emit "$1" "$("$dotnet_path" msbuild probe.csproj -nologo -getProperty:TargetPlatformVersion,_ShortPackageVersion,RecommendedXcodeVersion -getItem:MissingWorkloadPack 2>&1 < /dev/null)"
        }
        probe ios "$WATCHIOUS_FRAMEWORK-ios"
        [ "$WATCHIOUS_ANDROID" != true ] || probe android "$WATCHIOUS_FRAMEWORK-android"
    else
        emit sdk-error "$(cat error.txt)"
    fi
fi

if xcode="$(xcodebuild -version 2> error.txt < /dev/null)"; then
    emit xcode "$(printf '%s\n' "$xcode" | sed -n 's/^Xcode //p')"
    xcodebuild -license check > /dev/null 2>&1 < /dev/null || emit xcode-license missing
    for runtime in $(xcrun simctl list runtimes available 2> /dev/null < /dev/null | grep -o 'SimRuntime\.watchOS-[0-9-]*' | sed -e 's/.*watchOS-//' -e 's/-/./g'); do
        emit runtime "$runtime"
    done
    # The simulator that run-watch-app.sh creates.
    emit device-type "$(xcrun simctl list devicetypes 2> /dev/null < /dev/null | grep -o 'Apple-Watch-Series-[0-9]*-46mm' | sort -V | tail -1)"
else
    emit xcode-error "$(cat error.txt)"
fi

if [ "$WATCHIOUS_SIGNING" = true ]; then
    security find-identity -v -p codesigning < /dev/null | sed -n 's/^ *[0-9]*) \([0-9A-F]\{40\}\) "\(.*\)"$/identity=\1 \2/p'
    for profile in ~/Library/Developer/Xcode/UserData/Provisioning\ Profiles/*.mobileprovision ~/Library/MobileDevice/Provisioning\ Profiles/*.mobileprovision; do
        [ -f "$profile" ] || continue
        security cms -D -i "$profile" -o profile.plist 2> /dev/null < /dev/null || continue
        value() { plutil -extract "$1" raw profile.plist 2> /dev/null; }
        emit profile "$(value UUID)|$(value ExpirationDate)|$(value Entitlements.application-identifier)|$(value ApplicationIdentifierPrefix.0)|$(value Name)"
    done
fi
emit done true
