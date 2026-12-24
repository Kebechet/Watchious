#!/usr/bin/env bash
# Prints the functions of .NET for iOS that StartRuntime.c calls and the given libraries don't define, one per line:
#   check-start-up-functions.sh <host directory> <watchos or watchsimulator> <minimum watchOS version> <object to write> <library>...
# The compiler's list of what StartRuntime.c needs is the one that counts, so there is no second one to keep up to date.
set -euo pipefail

host_dir="$1"
sdk_name="$2"
min_os="$3"
object="$4"
shift 4

triple="arm64-apple-watchos$min_os"
if [ "$sdk_name" = watchsimulator ]; then
    triple="$triple-simulator"
fi

mkdir -p "$(dirname "$object")"
xcrun --sdk "$sdk_name" clang -target "$triple" -I "$host_dir" -c "$host_dir/StartRuntime.c" -o "$object"
needed="$(xcrun nm -uj "$object" | sort -u)"
defined="$(xcrun nm -gUj "$@" | sort -u)"
comm -23 <(printf '%s\n' "$needed") <(printf '%s\n' "$defined") | sed 's/^_//'
