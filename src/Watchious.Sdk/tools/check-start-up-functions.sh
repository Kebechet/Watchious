#!/usr/bin/env bash
# Compiles StartRuntime.c for the given libraries of .NET for iOS, and prints the functions that it calls and they don't define, one
# per line. link-watch-app.sh links the object, so what is checked here is what runs:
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
defined="$(xcrun nm -gUj "$@" | sort -u)"
start_up_flags=()
if grep -qx _dotnet_host_initialize <<< "$defined"; then
    start_up_flags=(-D WATCHIOUS_DOTNET_HOST)
fi
xcrun --sdk "$sdk_name" clang -target "$triple" -O2 -g -I "$host_dir" "${start_up_flags[@]+"${start_up_flags[@]}"}" \
    -c "$host_dir/StartRuntime.c" -o "$object"
needed="$(xcrun nm -uj "$object" | sort -u)"
comm -23 <(printf '%s\n' "$needed") <(printf '%s\n' "$defined") | sed 's/^_//'
