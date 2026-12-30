#!/usr/bin/env bash
# Builds the three apps for each watch, as release builds, and lists the size of each.
#
#   ./build.sh <developer key (.der)> [watch...]
#
# Needs monkeyc of the Connect IQ SDK on the PATH:
# https://developer.garmin.com/connect-iq/reference-guides/monkey-c-command-line-setup/
set -euo pipefail

key=${1:?"Usage: ./build.sh <developer key (.der)> [watch...]"}
shift
watches=("$@")
if [ ${#watches[@]} -eq 0 ]; then
    watches=(instinct2 fr255 fenix847mm)
fi

compiler=$(command -v monkeyc || command -v monkeyc.bat) || {
    echo "monkeyc isn't on the PATH" >&2
    exit 1
}
folder=$(cd "$(dirname "$0")" && pwd)
key=$(cd "$(dirname "$key")" && pwd)/$(basename "$key")
# monkeyc is a Windows program there.
if command -v cygpath > /dev/null; then
    folder=$(cygpath -m "$folder")
    key=$(cygpath -m "$key")
fi

mkdir -p "$folder/bin"
"$compiler" --version
printf '%-12s %-12s %10s\n' watch app bytes
for watch in "${watches[@]}"; do
    for app in empty handwritten translated; do
        output=$folder/bin/$app-$watch
        # The slow optimizations, for both speed and size. What the code and the data take is in the .txt file.
        "$compiler" -d "$watch" -f "$folder/$app/monkey.jungle" -o "$output.prg" -y "$key" -r -O 3pz --build-stats 0 > "$output.txt" 2>&1 || {
            cat "$output.txt" >&2
            exit 1
        }
        printf '%-12s %-12s %10s\n' "$watch" "$app" "$(wc -c < "$output.prg" | tr -d ' ')"
    done
done
