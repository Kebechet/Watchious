#!/usr/bin/env bash
# Selects an Xcode of a CI machine that has several, betas included, and prints which:
#
#   .github/scripts/select-xcode.sh newest             the newest one
#   .github/scripts/select-xcode.sh matching net10.0   the one that the installed .NET for iOS for net10.0 asks for, whose
#                                                      build refuses any other; else the newest one
#
#   DOTNET_ROOT   where .NET and its workloads are installed (for matching)
set -euo pipefail

xcodes="$(for app in /Applications/Xcode*.app; do
    [ ! -L "$app" ] || continue
    echo "$(plutil -extract CFBundleShortVersionString raw "$app/Contents/version.plist") $app"
done | sort -V)"
[ -n "$xcodes" ] || { echo "::error::There is no Xcode in /Applications." >&2; exit 1; }
xcode="$(printf '%s\n' "$xcodes" | tail -1)"

if [ "$1" = matching ]; then
    props="$(ls "$DOTNET_ROOT/packs/Microsoft.iOS.Sdk.$2"_*/*/targets/Microsoft.iOS.Sdk.Versions.props | sort -V | tail -1)"
    asked="$(sed -n 's|.*<RecommendedXcodeVersion>\(.*\)</RecommendedXcodeVersion>.*|\1|p' "$props")"
    matching="$(printf '%s\n' "$xcodes" | awk -v asked="$asked" '$1 == asked || index($1, asked ".") == 1' | tail -1)"
    if [ -n "$matching" ]; then
        xcode="$matching"
    else
        echo "::warning::.NET for iOS asks for Xcode $asked, which this machine doesn't have:" $xcodes
    fi
fi

sudo xcode-select -s "${xcode#* }"
echo "== $(xcodebuild -version | tr '\n' ' ')(${xcode#* })"
