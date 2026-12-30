#!/usr/bin/env bash
# Tests the packed Kebechet.Watchious.* packages the way an app outside this repository uses them. Inside the
# repository nothing uses them: Directory.Build.props switches the SDK to ProjectReferences, and the samples import the
# SDK by path. So this installs the packed template, Kebechet.Watchious.Templates, into a template folder of its own
# (dotnet new --debug:custom-hive, so the templates installed on the machine stay as they are), creates apps with
# dotnet new watchious in a folder outside the repository, with a nuget.config that clears every other package source,
# and checks:
#   - an app from the template names Kebechet.Watchious.Sdk of this version
#     (https://github.com/Kebechet/Watchious/issues/12), and --sdk-version names another; a template installed from its
#     source folder has no version of its own, so its app's restore fails (MSB4236) unless --sdk-version names one;
#   - the doctor (dotnet msbuild -t:WatchiousDoctor) works in a new app before its restore, finds everything on this
#     machine for the watch that is tested, and says that a watchOS app needs a Mac where there is none;
#   - restore takes exactly the Kebechet.Watchious.* packages of this version, and no old Watchious.* id;
#   - the SDK comes from its package (WatchiousVersion, WatchiousSdkDirectory);
#   - --platforms makes an app for one watch, whose project and files leave out the other;
#   - an app with Central Package Management restores (the SDK's implicit references, NU1008 otherwise), also when
#     Directory.Packages.props versions the packages the SDK adds, for another project (NU1009 otherwise);
#   - Kebechet.Watchious.Health, .Messaging and .Push add their Swift files to the watchOS host (WatchiousWatchOSHostSource);
#   - the app builds the desktop preview (net10.0), and the built preview and inspector serve their pages;
#   - --tests adds a project whose tests pass, with Kebechet.Watchious.Testing;
#   - the app builds for Wear OS (net10.0-android) in Release (R8), with the optional packages and the code the packages'
#     READMEs show (registering Messaging, Health and Push, injecting their services and an Essentials one), and its
#     merged manifest has what the packages need;
#   - the Material icons that the pages name are in the Release APK, and WATCHIOUS016 warns about one that only an
#     expression names; WATCHIOUS023 warns about a socket in the watchOS build alone; WATCHIOUS022 about a Watchious
#     package, or an iPhone project's Import, at another version than the SDK; WATCHIOUS019 about a property that a remote
#     Mac doesn't get; WATCHIOUS026 about dotnet watch on a watch whose .NET has no Hot Reload;
#   - with --watchos (macOS only), it builds for the watchOS simulator instead of Wear OS, with the optional packages
#     and that code, and their Swift files go into the watch app; and WATCHIOUS003 (the SDK's README) warns about an
#     untested .NET for iOS version, and fails the build when a start-up function is missing; a change of C# doesn't
#     compile the SwiftUI host again, and dotnet run lists the watch simulators; two static libraries with the same file
#     name are linked with the settings of their NativeReference items. That build needs Xcode and the ios workload; the
#     Wear OS one a JDK and the Android SDK. All restores need the android workload, since the template targets Wear OS
#     everywhere;
#   - with --preview, only this: an app made with --platforms watchos builds and serves its preview, its tests pass, and
#     dotnet watch changes it while it runs (a text, a page that failed, new pages, and a change that restarts it), which
#     needs no workload at all, so CI runs it on a machine with nothing but the .NET SDK;
#   - with --framework net11.0, all of this for apps made with that option, which target net11.0-*. The machine then
#     needs the .NET 11 SDK with its workloads and Android platform 37;
#   - live mode (dotnet build -t:WatchiousLive) takes its hosts from the SDK package; for the preview it says which
#     target framework to run it for, and how to start the app on the port it is given (WatchiousLivePort), and for
#     an Apple Watch it refuses a localhost address. On Wear OS it finds adb and asks it for the device it is given,
#     one that doesn't exist, so that no emulator or watch connected here is touched, and adb answers; with --watchos
#     it builds the watchOS live host for the simulator from the SDK package's sources, without starting it;
#   - dotnet build -t:WatchiousScreenshots says for the preview which target frameworks have a watch to take pictures of.
# Runs in bash on Linux and macOS and in Git Bash on Windows:
#
#   .github/scripts/package-smoke.sh [--watchos | --preview] [--framework net11.0] <package folder> <version> [work folder, default a new temp folder]
#
#   DOTNET          dotnet to build with (default: dotnet)
#   NUGET_PACKAGES  NuGet's global packages folder, as for dotnet itself
#
# NuGet keeps a restored package version in its global packages folder for good, so a test of a newly packed version
# must use a version that isn't there yet: the run fails when it is. Pack the packages to test with a throwaway version
# such as 0.0.0-smoke.<n> (.github/scripts/pack.sh 0.0.0-smoke.<n>), never a real version.
set -euo pipefail

WATCHOS=false
PREVIEW_ONLY=false
# What an app made without --framework targets.
FRAMEWORK=net10.0
FRAMEWORK_OPTION=()
while :; do
    case "${1:-}" in
        --watchos) WATCHOS=true; shift ;;
        --preview) PREVIEW_ONLY=true; shift ;;
        --framework) FRAMEWORK="${2:?--framework needs a target framework, such as net11.0}"; FRAMEWORK_OPTION=(--framework "$FRAMEWORK"); shift 2 ;;
        *) break ;;
    esac
done
if [ $# -lt 2 ] || [ $# -gt 3 ]; then
    echo "usage: $0 [--watchos | --preview] [--framework net11.0] <package folder> <version> [work folder]" >&2
    exit 2
fi
FEED_ARG="$1"
VERSION="$2"
WORK_ARG="${3:-}"
DOTNET="${DOTNET:-dotnet}"
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
TEMPLATE_SOURCE="$ROOT/src/Watchious.Templates/content/watchious"
IS_MACOS=false
[ "$(uname -s)" = "Darwin" ] && IS_MACOS=true

fail() {
    echo "::error::package smoke: $*" >&2
    exit 1
}

# dotnet is a Windows program in Git Bash, so paths it gets are in Windows form (pwd -W exists only there).
native_path() {
    if pwd -W > /dev/null 2>&1; then (cd "$1" && pwd -W); else (cd "$1" && pwd); fi
}

if [ "$WATCHOS" = true ] && [ "$IS_MACOS" != true ]; then
    fail "--watchos needs macOS (Xcode and the ios workload)."
fi
[ -d "$FEED_ARG" ] || fail "no package folder $FEED_ARG."
for package in Sdk Templates; do
    [ -f "$FEED_ARG/Kebechet.Watchious.$package.$VERSION.nupkg" ] || fail "no Kebechet.Watchious.$package.$VERSION.nupkg in $FEED_ARG."
done
FEED="$(native_path "$FEED_ARG")"

if [ -z "$WORK_ARG" ]; then
    WORK_ARG="$(mktemp -d "${TMPDIR:-/tmp}/watchious-smoke.XXXXXX")"
fi
mkdir -p "$WORK_ARG"
WORK_ABS="$(cd "$WORK_ARG" && pwd)"
ROOT_ABS="$(cd "$ROOT" && pwd)"
case "$WORK_ABS/" in
    "$ROOT_ABS"/*) fail "the work folder $WORK_ABS is inside the repository, whose Directory.Build.props would switch the SDK to the source projects." ;;
esac
# A Directory.Build.props, Directory.Build.targets or Directory.Packages.props above the apps would change them.
dir="$WORK_ABS"
while :; do
    for file in Directory.Build.props Directory.Build.targets Directory.Packages.props; do
        [ ! -f "$dir/$file" ] || fail "$dir/$file would apply to the test apps; use a work folder outside it."
    done
    parent="$(dirname "$dir")"
    [ "$parent" != "$dir" ] || break
    dir="$parent"
done
WORK="$(native_path "$WORK_ABS")"
LOGS="$WORK_ABS/logs"
mkdir -p "$LOGS"
echo "== package smoke: $VERSION from $FEED for $FRAMEWORK, in $WORK"

GLOBAL_PACKAGES="$("$DOTNET" nuget locals global-packages --list | tr -d '\r' | sed -n 's/^global-packages: //p')"
[ -n "$GLOBAL_PACKAGES" ] || fail "dotnet nuget locals didn't name the global packages folder."
VERSION_LOWER="$(printf '%s' "$VERSION" | tr '[:upper:]' '[:lower:]')"
if [ -d "$GLOBAL_PACKAGES/kebechet.watchious.sdk/$VERSION_LOWER" ]; then
    fail "Kebechet.Watchious.Sdk $VERSION is already in NuGet's global packages folder ($GLOBAL_PACKAGES), so restore would take that copy instead of the one in $FEED. Pack a new version (for example the next 0.0.0-smoke.<n>)."
fi

# Kebechet.Watchious.* only from the packed packages, everything else from nuget.org.
cat > "$WORK_ABS/nuget.config" <<EOF
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="watchious" value="$FEED" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="watchious">
      <package pattern="Kebechet.Watchious.*" />
    </packageSource>
    <packageSource key="nuget.org">
      <package pattern="*" />
    </packageSource>
  </packageSourceMapping>
</configuration>
EOF

TEMPLATE_HIVE="$WORK/template-hive"
TEMPLATE_SOURCE_HIVE="$WORK/template-hive-source"

# new_app <name> <template folder> <SDK version the project must name> [dotnet new options]: an app from the template
# installed in that template folder.
new_app() {
    local name="$1" hive="$2" sdk_version="$3" app="$WORK_ABS/$1" first_line
    shift 3
    [ ! -e "$app" ] || fail "$app already exists; use a new work folder."
    run "new-$name" "$DOTNET" new watchious -n "$name" -o "$WORK/$name" --no-update-check --debug:custom-hive "$hive" \
        ${FRAMEWORK_OPTION[@]+"${FRAMEWORK_OPTION[@]}"} "$@"
    [ -f "$app/$name.csproj" ] || fail "dotnet new watchious made no $name.csproj."
    first_line="$(head -1 "$app/$name.csproj" | tr -d '\r')"
    [ "$first_line" = "<Project Sdk=\"Kebechet.Watchious.Sdk/$sdk_version\">" ] \
        || fail "$name.csproj from the template starts with '$first_line', expected <Project Sdk=\"Kebechet.Watchious.Sdk/$sdk_version\">."
    echo "== $name.csproj names Kebechet.Watchious.Sdk/$sdk_version"
    # As every .NET template's app does. Inside the repository its Directory.Build.props sets both, which hid that the
    # template didn't: an app's own code then couldn't use List<T> or Task without usings. Read from the file, not
    # evaluated: an app made with --sdk-version names an SDK that doesn't exist.
    local setting
    for setting in ImplicitUsings Nullable; do
        grep -q "<$setting>enable</$setting>" "$app/$name.csproj" \
            || fail "$name.csproj from the template doesn't set $setting to enable."
    done
    # The pack leaves out names that start with a dot unless the project says otherwise.
    [ -f "$app/.gitignore" ] || fail "the app from the template has no .gitignore."
}

# A code block of docs/system-integration.md, which this test puts into its apps.
page_block() { # <language> <text in the block>
    tr -d '\r' < "$ROOT/docs/system-integration.md" | awk -v start="\`\`\`$1" -v text="$2" '
        $0 == start { inside = 1; block = ""; next }
        /^```$/ { if (inside && index(block, text)) printf "%s", block; inside = 0; next }
        inside { block = block $0 "\n" }'
}

# Adds lines before the project's closing tag.
add_to_project() {
    local project="$1" lines="$2"
    # Through the environment: macOS's awk refuses a newline in a -v value.
    SMOKE_LINES="$lines" awk '/^<\/Project>/ { print ENVIRON["SMOKE_LINES"] } { print }' "$project" > "$project.new"
    mv "$project.new" "$project"
}

run() {
    local log="$1"
    shift
    echo "== $*"
    "$@" 2>&1 | tee "$LOGS/$log.log"
}

# Starts a built app in the background and waits up to a minute for its page at the URL to contain the text; then
# stops the app.
check_served() {
    local log="$1" url="$2" text="$3" pid served=false
    shift 3
    echo "== $* ($url)"
    # The first answer can come before the app has even tried to listen, so another server on the port would pass.
    if curl -s "$url" > /dev/null 2>&1; then
        fail "$url is already served by another process, a preview left by an earlier run perhaps: stop it first."
    fi
    "$@" > "$LOGS/$log.log" 2>&1 &
    pid=$!
    for _ in $(seq 1 60); do
        # Not grep -q: it stops reading at the match, so on a page larger than the pipe buffer curl fails to write the
        # rest, and pipefail turns the match into a failure.
        if curl -sf "$url" 2>/dev/null | grep -F "$text" > /dev/null; then
            served=true
            break
        fi
        kill -0 "$pid" 2>/dev/null || break
        sleep 1
    done
    kill -0 "$pid" 2>/dev/null || served=false
    kill "$pid" 2>/dev/null || true
    wait "$pid" 2>/dev/null || true
    [ "$served" = true ] || fail "$url didn't serve a page with '$text' (log: $LOGS/$log.log)."
    echo "== $url served its page"
}

property() {
    "$DOTNET" msbuild "$1" -nologo "-getProperty:$2" "${@:3}" | tr -d '\r'
}

# read_apk <apk> <pattern>: the contents of its files with such names. files_of_apk <apk>: their names. The Git Bash of
# GitHub's Windows machines has no unzip; Windows' own tar reads zip files too, unlike Git Bash's.
if command -v unzip > /dev/null; then
    read_apk() { unzip -p "$1" "$2"; }
    files_of_apk() { unzip -Z1 "$1"; }
else
    read_apk() { "$(cygpath -S)/tar.exe" -xOf "$(cygpath -w "$1")" "$2"; }
    files_of_apk() { "$(cygpath -S)/tar.exe" -tf "$(cygpath -w "$1")"; }
fi

# java_code_of <apk>: the checksum of its classes.dex files.
java_code_of() {
    read_apk "$1" 'classes*.dex' | cksum
}

# Runs a command that must fail, with the text in its output.
expect_failure() {
    local log="$1" text="$2"
    shift 2
    echo "== $* (must fail)"
    if "$@" > "$LOGS/$log.log" 2>&1; then
        fail "'$*' succeeded, but it must fail (log: $LOGS/$log.log)."
    fi
    grep -qF -- "$text" "$LOGS/$log.log" || fail "'$*' failed without '$text' (log: $LOGS/$log.log)."
    echo "== it failed with: $text"
}

# Every Kebechet.Watchious.* package in the restore is of this version, the set is exactly the expected one, and no
# old Watchious.* id is there (an id the rename missed, which anyone could publish on nuget.org).
check_restore() {
    local app="$1" assets="$WORK_ABS/$1/obj/project.assets.json"
    shift
    [ -f "$assets" ] || fail "$app: no obj/project.assets.json after the restore."
    local old
    old="$(grep -oE '"Watchious\.[A-Za-z0-9.]+(/[^"]*)?"' "$assets" | sort -u || true)"
    [ -z "$old" ] || fail "$app: the restore has old Watchious.* ids: $(echo $old)"
    local resolved
    resolved="$(grep -oE '"Kebechet\.Watchious\.[A-Za-z0-9.]+/[^"]+"' "$assets" | tr -d '"' | sort -u || true)"
    local wrong
    wrong="$(printf '%s\n' "$resolved" | grep -v "/$VERSION\$" || true)"
    [ -z "$wrong" ] || fail "$app: packages of another version than $VERSION: $(echo $wrong)"
    local ids expected
    ids="$(printf '%s\n' "$resolved" | cut -d/ -f1 | sort -u | tr '\n' ' ')"
    expected="$(printf 'Kebechet.Watchious.%s\n' "$@" | sort -u | tr '\n' ' ')"
    [ "$ids" = "$expected" ] || fail "$app: the restore has [$ids], expected [$expected]."
    echo "== $app restored, all at $VERSION: $ids"
}

# What the SDK adds for each target framework the template has here: the preview, Wear OS, and watchOS on a Mac (the
# template adds it only there).
BASE_PACKAGES=(Controls Core Essentials Preview)
[ "$PREVIEW_ONLY" = true ] || BASE_PACKAGES+=(Hosts.WearOS)
[ "$IS_MACOS" = true ] && BASE_PACKAGES+=(Hosts.watchOS)

# 1. The template as it is; with --preview, for Apple Watch alone.
run install-template "$DOTNET" new install "$FEED/Kebechet.Watchious.Templates.$VERSION.nupkg" --debug:custom-hive "$TEMPLATE_HIVE"
if [ "$PREVIEW_ONLY" = true ]; then
    echo "== workloads on this machine:"
    "$DOTNET" workload list | sed -n '/^---/,/^$/p'
    new_app WatchiousApp1 "$TEMPLATE_HIVE" "$VERSION" --platforms watchos
else
    new_app WatchiousApp1 "$TEMPLATE_HIVE" "$VERSION"
fi
APP1="$WORK/WatchiousApp1/WatchiousApp1.csproj"
# Before the restore, which needs what the doctor looks for. A CI machine has the tools of one of the watches, and no adb
# server yet: one that the doctor starts must not hold on to the output that tee reads here, or this never ends.
doctor_options=()
if [ "$WATCHOS" = true ]; then
    doctor_options=("-p:TargetFrameworks=$FRAMEWORK-watchos")
elif [ "$PREVIEW_ONLY" != true ]; then
    doctor_options=("-p:TargetFrameworks=$FRAMEWORK-android")
fi
run doctor "$DOTNET" msbuild "$APP1" -t:WatchiousDoctor -nologo ${doctor_options[@]+"${doctor_options[@]}"}
grep -qF "Everything is there." "$LOGS/doctor.log" || fail "the doctor didn't say that everything is there (log: $LOGS/doctor.log)."
if [ "$IS_MACOS" != true ]; then
    expect_failure doctor-without-mac "error WATCHIOUS018" \
        "$DOTNET" msbuild "$APP1" -t:WatchiousDoctor -nologo "-p:TargetFrameworks=$FRAMEWORK-watchos"
fi
run restore-app "$DOTNET" restore "$APP1" -nologo
check_restore WatchiousApp1 "${BASE_PACKAGES[@]}"
use_project_references="$(property "$APP1" WatchiousUseProjectReferences -p:TargetFramework=$FRAMEWORK)"
[ -z "$use_project_references" ] || fail "WatchiousApp1 uses the SDK's source projects (WatchiousUseProjectReferences=$use_project_references)."
watchious_version="$(property "$APP1" WatchiousVersion -p:TargetFramework=$FRAMEWORK)"
[ "$watchious_version" = "$VERSION" ] || fail "the SDK's WatchiousVersion is '$watchious_version', expected $VERSION."
sdk_directory="$(property "$APP1" WatchiousSdkDirectory -p:TargetFramework=$FRAMEWORK)"
grep -qi "kebechet.watchious.sdk/$VERSION_LOWER/\$" <<< "${sdk_directory//\\//}" \
    || fail "the SDK isn't the package: WatchiousSdkDirectory is '$sdk_directory'."
echo "== the SDK is the package: $sdk_directory"
mkdir -p "$WORK_ABS/WatchiousApp1/Resources/Raw/plans"
echo '{ "name": "Week 1" }' > "$WORK_ABS/WatchiousApp1/Resources/Raw/plans/week.json"
# No build reads a font's bytes.
mkdir -p "$WORK_ABS/WatchiousApp1/Resources/Fonts"
echo 'font' > "$WORK_ABS/WatchiousApp1/Resources/Fonts/Smoke-Regular.ttf"
mkdir -p "$WORK_ABS/WatchiousApp1/Simulation"
echo '<gpx><trk><trkseg><trkpt lat="48.1486" lon="17.1077"/></trkseg></trk></gpx>' > "$WORK_ABS/WatchiousApp1/Simulation/morning_run.gpx"
run build-preview "$DOTNET" build "$APP1" -f $FRAMEWORK -nologo
# dotnet run -f <framework> [-- --inspector] (Kebechet.Watchious.Preview's README), on ports of their own (-- --urls=...).
preview_dll=WatchiousApp1/bin/Debug/$FRAMEWORK/WatchiousApp1.dll
[ -f "$WORK_ABS/$preview_dll" ] || fail "the preview build made no $WORK/$preview_dll."
preview_app="$WORK/$preview_dll"
# The languages of the template's Resources/Strings*.resx, for the preview's choice of them and its pages.
grep -q '"Watchious.Languages": "en,de"' "${WORK_ABS}/${preview_dll%.dll}.runtimeconfig.json" && [ -f "$WORK_ABS/$(dirname "$preview_dll")/de/WatchiousApp1.resources.dll" ] \
    || fail "the preview doesn't have the languages of the template's texts, en and de."
echo "== the preview has the template's languages"
[ -f "$WORK_ABS/$(dirname "$preview_dll")/Resources/Raw/plans/week.json" ] || fail "the preview doesn't have the app's file of Resources/Raw."
echo "== the preview has the app's file of Resources/Raw"
[ -f "$WORK_ABS/$(dirname "$preview_dll")/Resources/Fonts/Smoke-Regular.ttf" ] || fail "the preview doesn't have the app's font."
echo "== the preview has the app's font"
[ ! -e "$WORK_ABS/$(dirname "$preview_dll")/Properties" ] || fail "the preview's output has the project's folder Properties, which is only for dotnet run and Visual Studio."
# With the app's route of the folder Simulation in the list for the simulated watch.
check_served run-preview http://localhost:5390/ '<option value="" selected>morning_run</option>' \
    "$DOTNET" "$preview_app" --no-browser --urls=http://localhost:5390
check_served run-preview-script http://localhost:5391/preview.js 'function' \
    "$DOTNET" "$preview_app" --no-browser --urls=http://localhost:5391
# The target creates this user's token and the app reads it, as when a live host starts before the app.
live_token="$(property "$APP1" WatchiousLiveToken -p:TargetFramework=$FRAMEWORK -t:_WatchiousReadLiveToken)"
grep -qE '^[0-9a-f]{32}$' <<< "$live_token" || fail "the SDK's live token is '$live_token', not 32 hexadecimal digits."
check_served run-inspector "http://localhost:5392/$live_token/" '<title>Watchious inspector</title>' \
    "$DOTNET" "$preview_app" --inspector --no-browser --urls=http://localhost:5392
# The app and its tests get a folder each. A dash can't be in a namespace, so this name has two forms.
tested_platforms=()
[ "$PREVIEW_ONLY" != true ] || tested_platforms=(--platforms watchos)
run new-tested "$DOTNET" new watchious -n Watchious-Tested -o "$WORK/Watchious-Tested" --tests --no-update-check --debug:custom-hive "$TEMPLATE_HIVE" \
    ${FRAMEWORK_OPTION[@]+"${FRAMEWORK_OPTION[@]}"} ${tested_platforms[@]+"${tested_platforms[@]}"}
[ -f "$WORK_ABS/Watchious-Tested/Watchious-Tested.slnx" ] && [ -f "$WORK_ABS/Watchious-Tested/.gitignore" ] \
    || fail "dotnet new watchious --tests made no Watchious-Tested.slnx or .gitignore."
# In the app's folder: dotnet test takes its runner from the global.json of the folder it is called in, and the repository's names another.
(cd "$WORK_ABS/Watchious-Tested" && DOTNET_CLI_UI_LANGUAGE=en run test-tested "$DOTNET" test Watchious-Tested.Tests -nologo)
grep -qE 'Passed: +2,' "$LOGS/test-tested.log" || fail "the template's two tests didn't run (log: $LOGS/test-tested.log)."
check_restore Watchious-Tested/Watchious-Tested.Tests Controls Core Essentials Preview Testing
echo "== the template's tests pass"

# dotnet watch (README, "Hot Reload") on WatchiousApp1. start_watch <log> <url> <the app's arguments>.
start_watch() {
    local log="$1" url="$2"
    shift 2
    echo "== dotnet watch -f $FRAMEWORK -- $* --urls=$url"
    (cd "$WORK_ABS/WatchiousApp1" && exec "$DOTNET" watch --non-interactive -f $FRAMEWORK -- "$@" "--urls=$url" > "$LOGS/$log.log" 2>&1) &
    watch_pid=$!
    watch_url="$url"
    watch_log="$LOGS/$log.log"
}

# The app is a process of its own, which outlives dotnet watch when that is ended.
stop_watch() {
    kill "$watch_pid" 2>/dev/null || true
    wait "$watch_pid" 2>/dev/null || true
    ! command -v pkill > /dev/null || pkill -f -- "--urls=$watch_url" || true
}

# wait_until <seconds> <what> <command…>
wait_until() {
    local seconds="$1" what="$2" end
    shift 2
    end=$((SECONDS + seconds))
    until "$@"; do
        [ "$SECONDS" -lt "$end" ] || { stop_watch; fail "after $seconds seconds dotnet watch hasn't shown $what (log: $watch_log)."; }
        sleep 0.3
    done
    echo "== dotnet watch: $what"
}

# running_code <base url>: the process and the number of the changes it got.
running_code() {
    curl -sf "$1/running-code"
}

has_other_code() {
    local now
    now="$(running_code "$1")" && [ "$now" != "$2" ]
}

is_restarted() {
    local now
    now="$(running_code "$1")" && [ "${now%-*}" != "${2%-*}" ]
}

if [ "$PREVIEW_ONLY" = true ]; then
    page="$WORK_ABS/WatchiousApp1/MainPage.razor"
    edit_page() {
        local text
        text="$(cat "$page")"
        grep -qF -- "$1" <<< "$text" || { stop_watch; fail "the template's MainPage.razor has no '$1'."; }
        printf '%s\n' "${text/"$1"/$2}" > "$page"
    }

    add_page() {
        printf '@page "/%s"\n@inherits PageBase\n<Label>This is %s</Label>\n' "$1" "$1" > "$WORK_ABS/WatchiousApp1/$2.razor"
    }

    # Live mode, whose watch talks plain HTTP: curl is the watch (WatchiousLive.cs has the protocol).
    live=http://localhost:5393/$live_token
    start_session() {
        session="$(curl -sf -X POST "$live/live/start?platform=wearos&width=454&height=454&density=2&isRound=true")"
    }

    # In all that the app has sent since the session's start, as it is sent again until the watch confirms it.
    has_sent() {
        curl -sf --max-time 30 "$live/live/messages?session=$session&ack=0" | grep -aF -- "$1" > /dev/null
    }

    start_watch watch-live http://localhost:5393 --live
    wait_until 180 "the app's start" start_session
    wait_until 30 "the page" has_sent "Hello, watch!"
    edit_page 'Text="+1"' 'Text="Plus one"'
    wait_until 30 "a changed text" has_sent "Plus one"
    edit_page '@Texts["Count", count]' '@(count == 0 ? throw new InvalidOperationException("Broken") : count)'
    wait_until 30 "a page that fails" has_sent "Something went wrong"
    edit_page '@(count == 0 ? throw new InvalidOperationException("Broken") : count)' '@("Fixed " + count)'
    wait_until 30 "the page whose error was fixed" has_sent "Fixed 0"
    # The first route of an app adds an attribute to its assembly, for which dotnet watch starts the app again.
    before="$(running_code "$live")"
    add_page second SecondPage
    wait_until 60 "the app with its first route" has_other_code "$live" "$before"
    wait_until 30 "a session of the app that runs now" start_session
    before="$(running_code "$live")"
    add_page third ThirdPage
    wait_until 60 "the app with another route" has_other_code "$live" "$before"
    curl -sf -X POST "$live/live/events?session=$session" -d '{"route":"/third"}' > /dev/null || fail "the app didn't take a route."
    wait_until 30 "the page of the new route" has_sent "This is third"
    stop_watch

    # The preview opens the browser once: a page that is still there after a restart comes back by itself. Linux looks for the
    # browser in the PATH.
    if [ "$(uname -s)" = Linux ]; then
        mkdir -p "$WORK_ABS/browser"
        printf '#!/bin/sh\necho "$1" >> "%s"\n' "$LOGS/browser.txt" > "$WORK_ABS/browser/xdg-open"
        chmod +x "$WORK_ABS/browser/xdg-open"
        opened() { [ "$(grep -c . "$LOGS/browser.txt" 2>/dev/null)" = "$1" ]; }
        restarts="$WORK_ABS/WatchiousApp1/Restarts.cs"
        echo 'public class Restarts;' > "$restarts"
        preview=http://localhost:5394
        PATH="$WORK_ABS/browser:$PATH" start_watch watch-preview $preview
        wait_until 180 "the page in the browser" opened 1
        before="$(running_code $preview)"
        echo 'public struct Restarts;' > "$restarts"
        # What the page asks until the app is there again (running-code.js).
        wait_until 60 "a restart, for a page that waits for it" is_restarted $preview "$before"
        sleep 4
        opened 1 || { stop_watch; fail "dotnet watch opened another page, although one was waiting (log: $watch_log)."; }
        echo 'public class Restarts;' > "$restarts"
        wait_until 60 "a page in the browser again, after a restart without one" opened 2
        stop_watch
    fi

    # The template's profiles for dotnet run and Visual Studio.
    check_served run-profile-live "http://localhost:5293/$live_token/" '<title>Watchious live</title>' \
        "$DOTNET" run --project "$APP1" -f $FRAMEWORK --launch-profile Live
    grep -qF '"Preview"' "$WORK_ABS/WatchiousApp1/Properties/launchSettings.json" && grep -qF '"commandLineArgs": "--inspector"' "$WORK_ABS/WatchiousApp1/Properties/launchSettings.json" \
        || fail "the template has no launch profiles for the preview and the inspector."
    echo "== package smoke passed for the preview: $VERSION (logs in $LOGS)"
    exit 0
fi

# An app for one watch leaves the other one out.
check_platforms() {
    local name="$1" expected="$2" expected_with_mac="$3" frameworks
    shift 3
    new_app "$name" "$TEMPLATE_HIVE" "$VERSION" "$@"
    if [ "$IS_MACOS" != true ]; then
        frameworks="$(property "$WORK/$name/$name.csproj" TargetFrameworks)"
        [ "$frameworks" = "$expected" ] || fail "an app made with '$*' targets '$frameworks', expected '$expected'."
    fi
    frameworks="$(property "$WORK/$name/$name.csproj" TargetFrameworks -p:WatchiousRemoteMac=user@host)"
    [ "$frameworks" = "$expected_with_mac" ] || fail "with a Mac, an app made with '$*' targets '$frameworks', expected '$expected_with_mac'."
}
check_platforms WatchiousBoth "$FRAMEWORK-android;$FRAMEWORK" "$FRAMEWORK-android;$FRAMEWORK-watchos;$FRAMEWORK" --platforms wearos --platforms watchos
check_platforms WatchiousWearOS "$FRAMEWORK-android;$FRAMEWORK" "$FRAMEWORK-android;$FRAMEWORK" --platforms wearos
check_platforms WatchiousWatchOS "$FRAMEWORK" "$FRAMEWORK-watchos;$FRAMEWORK" --platforms watchos
[ -f "$WORK_ABS/WatchiousWearOS/Platforms/WearOS/MainActivity.cs" ] || fail "an app for Wear OS has no Platforms/WearOS."
[ ! -e "$WORK_ABS/WatchiousWatchOS/Platforms/WearOS" ] || fail "an app for Apple Watch alone has a Platforms/WearOS folder."
echo "== --platforms makes an app for one watch or both"

# 2. With the optional packages, at the SDK's version.
new_app WatchiousOptional "$TEMPLATE_HIVE" "$VERSION"
APP2="$WORK/WatchiousOptional/WatchiousOptional.csproj"
add_to_project "$WORK_ABS/WatchiousOptional/WatchiousOptional.csproj" '
  <ItemGroup>
    <PackageReference Include="Kebechet.Watchious.Health" Version="$(WatchiousVersion)" />
    <PackageReference Include="Kebechet.Watchious.Messaging" Version="$(WatchiousVersion)" />
    <PackageReference Include="Kebechet.Watchious.Push" Version="$(WatchiousVersion)" />
  </ItemGroup>

  <ItemGroup>
    <WatchiousUsageDescription Include="Location" Text="Shows where you are; &quot;near&quot; &amp; far, 50 % of it." />
    <WatchiousUsageDescription Include="Location" Language="de" Text="Zeigt, wo du bist." />
    <WatchiousUsageDescription Include="LocationAlways;Microphone;Bluetooth" Text="Asked for through IPermissions." />
    <WatchiousApplicationTitle Include="It&apos;s &quot;Watchious&quot; &amp; &lt;3" Language="de" />
    <WatchiousApplicationTitle Include="Meu app" Language="pt-BR" />
  </ItemGroup>
'
# The code the packages' READMEs show.
program="$WORK_ABS/WatchiousOptional/WatchiousProgram.cs"
awk '/^using Watchious\.Hosting;/ { print "using Watchious.Health;" }
     { print }
     /^using Watchious\.Hosting;/ { print "using Watchious.Messaging;"; print "using Watchious.Push;" }
     /builder\.UseWatchiousApp</ { print "        builder.Services.AddPhoneMessaging();"; print "        builder.Services.AddWatchiousHealth();"; print "        builder.Services.AddPushNotifications();" }' \
    "$program" > "$program.new"
mv "$program.new" "$program"
grep -q 'AddPhoneMessaging' "$program" && grep -q 'AddPushNotifications' "$program" && grep -q 'AddWatchiousHealth' "$program" && grep -q '^using Watchious.Health;' "$program" \
    || fail "the template's WatchiousProgram.cs no longer has the lines the READMEs' registrations go after."
cat > "$WORK_ABS/WatchiousOptional/ReadmeServices.razor" <<'EOF'
@using Watchious.Essentials
@using Watchious.Health
@using Watchious.Messaging
@using Watchious.Push
@inject IGeolocation Geolocation
@inject IHaptics Haptics
@inject IHealthService Health
@inject IPhoneMessaging PhoneMessaging
@inject IPushNotifications Push

<Button Text="Done" OnClick="() => Haptics.Play(HapticFeedback.Success)" />
EOF
# Two icons that the page names, one that it doesn't, one that Compose doesn't have, and a socket.
cat > "$WORK_ABS/WatchiousOptional/Traps.razor" <<'EOF'
<Image MaterialIcon="Hiking" />
<Image MaterialIcon="@_icon" />
<Image MaterialIcon="_3dRotation" />
<Image MaterialIcon="Foggy" />

@code {
    private readonly string _icon = "Sailing";
    private readonly System.Net.WebSockets.ClientWebSocket _socket = new();
}
EOF
# An SVG that is drawn in a size of its own, and a PNG of 600 x 600, which is too large for a watch.
mkdir -p "$WORK_ABS/WatchiousOptional/Resources/Images"
printf '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 8 8"><circle cx="4" cy="4" r="4"/></svg>\n' \
    > "$WORK_ABS/WatchiousOptional/Resources/Images/smoke_logo.svg"
printf '%s' 'iVBORw0KGgoAAAANSUhEUgAAAlgAAAJYAQAAAACWHaVxAAAAtklEQVR42u3MMQ0AAAwDoPo33ZpYsgcEkN6Jy+VyuVwul8vlcrlcLpfL5XK5XC6Xy+VyuVwul8vlcrlcLpfL5XK5XC6Xy+VyuVwul8vlcrlcLpfL5XK5XC6Xy+VyuVwul8vlcrlcLpfL5XK5XC6Xy+VyuVwul8vlcrlcLpfL5XK5XC6Xy+VyuVwul8vlcrlcLpfL5XK5XC6Xy+VyuVwul8vlcrlcLpfL5XK5XC6Xy+VyuVwu18M1nqEiemOHnqAAAAAASUVORK5CYII=' \
    | base64 --decode > "$WORK_ABS/WatchiousOptional/Resources/Images/smoke_photo.png"
# A file of the app's own in a folder, and a notification sound, whose bytes no build reads.
mkdir -p "$WORK_ABS/WatchiousOptional/Resources/Raw/plans" "$WORK_ABS/WatchiousOptional/Resources/Sounds"
echo '{ "name": "Week 1" }' > "$WORK_ABS/WatchiousOptional/Resources/Raw/plans/week.json"
mkdir -p "$WORK_ABS/WatchiousOptional/Resources/Fonts"
cp "$WORK_ABS/WatchiousApp1/Resources/Fonts/Smoke-Regular.ttf" "$WORK_ABS/WatchiousOptional/Resources/Fonts/"
mkdir -p "$WORK_ABS/WatchiousOptional/Simulation"
cp "$WORK_ABS/WatchiousApp1/Simulation/morning_run.gpx" "$WORK_ABS/WatchiousOptional/Simulation/"
echo '{ "answers": [] }' > "$WORK_ABS/WatchiousOptional/Simulation/phone.json"
echo 'RIFF' > "$WORK_ABS/WatchiousOptional/Resources/Sounds/smoke_chime.wav"
add_to_project "$WORK_ABS/WatchiousOptional/WatchiousOptional.csproj" '
  <ItemGroup>
    <WatchiousImage Update="Resources/Images/smoke_logo.svg" BaseSize="40" />
    <WatchiousNotificationSound Include="Resources/Sounds/smoke_chime.wav" />
  </ItemGroup>
'
# An invented Firebase project. Push finds the file itself, and the Release build below makes Android resources of it.
cat > "$WORK_ABS/WatchiousOptional/Platforms/WearOS/google-services.json" <<EOF
{
  "project_info": { "project_number": "123456789012", "project_id": "watchious-smoke" },
  "client": [ {
    "client_info": {
      "mobilesdk_app_id": "1:123456789012:android:0123456789abcdef",
      "android_client_info": { "package_name": "$("$DOTNET" msbuild "$APP2" -nologo -getProperty:ApplicationId | tr -d '\r')" }
    },
    "api_key": [ { "current_key": "not-a-key" } ]
  } ],
  "configuration_version": "1"
}
EOF
run restore-optional "$DOTNET" restore "$APP2" -nologo
check_restore WatchiousOptional "${BASE_PACKAGES[@]}" Health Messaging Push
host_sources="$("$DOTNET" msbuild "$APP2" -nologo -getItem:WatchiousWatchOSHostSource -p:TargetFramework=$FRAMEWORK | tr -d '\r' | tr -s '\\/' '/')"
printf '%s\n' "$host_sources" > "$LOGS/host-sources.json"
grep -qiE "kebechet\.watchious\.health/$VERSION_LOWER/.*HealthKitWorkout\.swift" <<< "$host_sources" \
    || fail "Kebechet.Watchious.Health added no HealthKitWorkout.swift to WatchiousWatchOSHostSource (is its build/ targets file named after the package?)."
grep -qiE "kebechet\.watchious\.messaging/$VERSION_LOWER/.*WatchConnectivity\.swift" <<< "$host_sources" \
    || fail "Kebechet.Watchious.Messaging added no WatchConnectivity.swift to WatchiousWatchOSHostSource (is its build/ targets file named after the package?)."
grep -qiE "kebechet\.watchious\.push/$VERSION_LOWER/.*Push\.swift" <<< "$host_sources" \
    || fail "Kebechet.Watchious.Push added no Push.swift to WatchiousWatchOSHostSource (is its build/ targets file named after the package?)."
echo "== Health, Messaging and Push add their Swift to the watchOS host"
expect_failure languages 'error WATCHIOUS029: Watchious: not a language: Slovak_SK' \
    "$DOTNET" msbuild "$APP2" -nologo -t:_WatchiousFindLanguages -p:TargetFramework=$FRAMEWORK -p:WatchiousLanguages=Slovak_SK
echo "== WATCHIOUS029: an error for something that isn't a language"
"$DOTNET" msbuild "$APP2" -nologo -getItem:GoogleServicesJson -p:TargetFramework=$FRAMEWORK-android | grep 'google-services\.json' > /dev/null \
    || fail "Kebechet.Watchious.Push didn't find Platforms/WearOS/google-services.json."
echo "== Push finds the app's google-services.json"
# The app of docs/system-integration.md, with its complication and card and the packages that the page names. The Wear OS part and the watchOS part
# below build it.
new_app MyWatchApp "$TEMPLATE_HIVE" "$VERSION"
{ printf 'using Watchious.Essentials;\n\nnamespace MyWatchApp;\n\n'; page_block csharp 'class Steps('; } > "$WORK_ABS/MyWatchApp/Steps.cs"
add_to_project "$WORK_ABS/MyWatchApp/MyWatchApp.csproj" '
  <ItemGroup>
    <PackageReference Include="Kebechet.Watchious.ActivityRecognition" Version="$(WatchiousVersion)" />
    <PackageReference Include="Kebechet.Watchious.Audio" Version="$(WatchiousVersion)" />
    <PackageReference Include="Kebechet.Watchious.Authentication" Version="$(WatchiousVersion)" />
    <PackageReference Include="Kebechet.Watchious.Bluetooth" Version="$(WatchiousVersion)" />
    <PackageReference Include="Kebechet.Watchious.Controls.Maps" Version="$(WatchiousVersion)" />
    <PackageReference Include="Kebechet.Watchious.Maps" Version="$(WatchiousVersion)" />
    <PackageReference Include="Kebechet.Watchious.Media" Version="$(WatchiousVersion)" />
    <PackageReference Include="Kebechet.Watchious.FoundationModels" Version="$(WatchiousVersion)" />
    <PackageReference Include="Kebechet.Watchious.InAppBilling" Version="$(WatchiousVersion)" />
    <PackageReference Include="Kebechet.Watchious.Messaging" Version="$(WatchiousVersion)" />
    <PackageReference Include="Kebechet.Watchious.Push" Version="$(WatchiousVersion)" />
  </ItemGroup>'
for class in StepsComplication StepsCard DepartureFromAfar AddSteps ShowWeek RemindersToggle; do
    page_block csharp "class $class" > "$WORK_ABS/MyWatchApp/$class.cs"
    grep -q "class $class" "$WORK_ABS/MyWatchApp/$class.cs" || fail "docs/system-integration.md no longer has the code of $class."
done
page_program="$WORK_ABS/MyWatchApp/WatchiousProgram.cs"
{ page_block csharp 'AddComplication<StepsComplication>'; page_block csharp 'AddGlanceCard<StepsCard>'
    page_block csharp 'AddPushHandler<DepartureFromAfar>'; page_block csharp 'AddAppIntent<AddSteps>'
    page_block csharp 'AddControlToggle<RemindersToggle>'; page_block csharp 'AddWatchFace()'
    printf 'using Watchious.ActivityRecognition;\nusing Watchious.Audio;\nusing Watchious.Authentication;\nusing Watchious.Bluetooth;\nusing Watchious.FoundationModels;\nusing Watchious.InAppBilling;\nusing Watchious.Maps;\nusing Watchious.Media;\nbuilder.Services.AddActivityRecognition();\nbuilder.Services.AddAppleSignIn();\nbuilder.Services.AddAudio();\nbuilder.Services.AddBluetooth();\nbuilder.Services.AddCredentialManager();\nbuilder.Services.AddInAppBilling();\nbuilder.Services.AddMaps();\nbuilder.Services.AddMediaPlayer();\nbuilder.Services.AddPrivateCloudCompute();\n'; } > "$WORK_ABS/registration.txt"
awk -v registration="$WORK_ABS/registration.txt" 'BEGIN { while ((getline line < registration) > 0) if (line ~ /^using /) print line; else if (line != "") lines = lines "        " line "\n" }
     { print }
     /builder\.UseWatchiousApp</ { printf "%s", lines }' "$page_program" > "$page_program.new"
mv "$page_program.new" "$page_program"
grep -q 'AddComplication<StepsComplication>' "$page_program" && grep -q 'AddGlanceCard<StepsCard>' "$page_program" \
    && grep -q '^using Watchious.Glance;' "$page_program" && grep -q 'AddPushHandler<DepartureFromAfar>' "$page_program" \
    || fail "docs/system-integration.md no longer registers its complication, its card and its handler, or the template's WatchiousProgram.cs has no lines for them."
add_to_project "$WORK_ABS/MyWatchApp/MyWatchApp.csproj" "$(page_block xml 'WatchiousComplication Include="steps" Title')"
add_to_project "$WORK_ABS/MyWatchApp/MyWatchApp.csproj" "$(page_block xml 'WatchiousGlanceCard Include="steps" Title')"
add_to_project "$WORK_ABS/MyWatchApp/MyWatchApp.csproj" "$(page_block xml 'WatchiousAppIntent Include="add_steps" Title')"
add_to_project "$WORK_ABS/MyWatchApp/MyWatchApp.csproj" "$(page_block xml 'WatchiousControlWidget Include="week" Title')"
add_to_project "$WORK_ABS/MyWatchApp/MyWatchApp.csproj" "$(page_block xml 'WatchiousWatchFace Include="Platforms/WearOS/WatchFace" Title')"
mkdir -p "$WORK_ABS/MyWatchApp/Platforms/WearOS/WatchFace/raw" "$WORK_ABS/MyWatchApp/Platforms/WearOS/WatchFace/drawable"
page_block xml '<WatchFace ' > "$WORK_ABS/MyWatchApp/Platforms/WearOS/WatchFace/raw/watchface.xml"
cp "$WORK_ABS/WatchiousOptional/Resources/Images/smoke_photo.png" "$WORK_ABS/MyWatchApp/Platforms/WearOS/WatchFace/drawable/preview.png"
page_block razor '@inject IWatchFace WatchFace' > "$WORK_ABS/MyWatchApp/WatchFacePage.razor"
grep -q 'primaryProvider="steps"' "$WORK_ABS/MyWatchApp/Platforms/WearOS/WatchFace/raw/watchface.xml" && grep -q 'ActivateAsync' "$WORK_ABS/MyWatchApp/WatchFacePage.razor" \
    || fail "docs/system-integration.md no longer has the watch face or its page."
add_to_project "$WORK_ABS/MyWatchApp/MyWatchApp.csproj" "
  <ItemGroup Condition=\"'\$(PhraseOfTheTest)' == 'true'\">
    <WatchiousAppIntent Update=\"add_steps\" Phrases=\"Add steps\" />
  </ItemGroup>
  <ItemGroup Condition=\"'\$(ControlOfTheTest)' == 'true'\">
    <WatchiousControlWidget Update=\"week\" Route=\"\" />
  </ItemGroup>
  <ItemGroup Condition=\"'\$(FaceOfTheTest)' == 'true'\">
    <WatchiousComplication Update=\"steps\" Types=\"RangedValue\" />
  </ItemGroup>"
cat > "$WORK_ABS/MyWatchApp/MapPage.razor" <<'EOF_PAGE'
@page "/map"
@using Watchious.Controls.Maps
@using Watchious.Essentials

<Map IsShowingUser="true">
    <Pin Location="@(new Location(48.142, 17.1))" Label="Castle" />
</Map>
EOF_PAGE
cat > "$WORK_ABS/MyWatchApp/MemoPage.razor" <<'EOF_PAGE'
@page "/memo"
@using Watchious.Audio
@inject IAudioManager Audio

<Button Text="Record" OnClick="RecordAsync" />

@code {
    private Task RecordAsync() => Audio.CreateRecorder(new AudioRecorderOptions { Background = new BackgroundRecording { Text = "Memo" } }).StartAsync();
}
EOF_PAGE
run optional-restore "$DOTNET" restore "$WORK/MyWatchApp/MyWatchApp.csproj" -nologo
"$DOTNET" msbuild "$WORK/MyWatchApp/MyWatchApp.csproj" -nologo -getItem:WatchiousWatchOSHostSource -p:TargetFramework=$FRAMEWORK | tr -d '\r' | tr -s '\\/' '/' \
    > "$LOGS/optional-host-sources.json"
for package in ActivityRecognition AppIntents Audio Authentication Bluetooth FoundationModels InAppBilling Maps Media; do
    grep -qiE "kebechet\.watchious\.$package/$VERSION_LOWER/.*$package\.swift" "$LOGS/optional-host-sources.json" \
        || fail "Kebechet.Watchious.$package added no $package.swift to WatchiousWatchOSHostSource (is its build/ targets file named after the package?)."
done
grep -qiE "kebechet\.watchious\.controls\.maps/$VERSION_LOWER/.*Map\.swift" "$LOGS/optional-host-sources.json" \
    && grep -q '"NativeViewSource": "WatchiousMapViews"' "$LOGS/optional-host-sources.json" \
    || fail "Kebechet.Watchious.Controls.Maps added no Map.swift that registers its view to WatchiousWatchOSHostSource (is its build/ targets file named after the package?)."
grep -q '"NativeViewSource": "WatchiousAuthenticationViews"' "$LOGS/optional-host-sources.json" \
    || fail "Kebechet.Watchious.Authentication doesn't register Apple's button."
"$DOTNET" msbuild "$WORK/MyWatchApp/MyWatchApp.csproj" -nologo -getItem:WatchiousBackgroundMode -p:TargetFramework=$FRAMEWORK | grep '"Identity": "audio"' > /dev/null \
    || fail "Kebechet.Watchious.Media doesn't give the app the background mode audio, without which an Apple Watch ends its music with the screen."
if [ "$WATCHOS" = true ]; then
    expect_failure package-declarations 'WATCHIOUS012: Watchious: Kebechet.Watchious.ActivityRecognition needs <WatchiousUsageDescription Include="Motion"' \
        "$DOTNET" msbuild "$WORK/MyWatchApp/MyWatchApp.csproj" -nologo -t:_WatchiousWriteDeclarations -p:TargetFramework=$FRAMEWORK-watchos
    grep -qF 'WATCHIOUS012: Watchious: Kebechet.Watchious.Bluetooth needs <WatchiousUsageDescription Include="Bluetooth"' "$LOGS/package-declarations.log" \
        || fail "the build doesn't say that Kebechet.Watchious.Bluetooth needs the text of its permission (log: $LOGS/package-declarations.log)."
    echo "== WATCHIOUS012: ActivityRecognition and Bluetooth ask for the texts of their permissions"
fi
add_to_project "$WORK_ABS/MyWatchApp/MyWatchApp.csproj" '
  <PropertyGroup>
    <WatchiousBackgroundRecording>true</WatchiousBackgroundRecording>
  </PropertyGroup>
  <ItemGroup>
    <WatchiousUsageDescription Include="Bluetooth" Text="Reads your heart rate strap." />
    <WatchiousUsageDescription Include="Microphone" Text="Records your memos." />
    <WatchiousUsageDescription Include="Motion" Text="Shows whether you walk or run." />
  </ItemGroup>'
echo "== ActivityRecognition, AppIntents, Audio, Authentication, Bluetooth, FoundationModels, InAppBilling, Maps, Media and Controls.Maps add their Swift to the watchOS host"
if [ "$WATCHOS" != true ]; then
    link_tool="$(property "$APP2" AndroidLinkTool -p:TargetFramework=$FRAMEWORK-android -p:Configuration=Release)"
    [ "$link_tool" = "r8" ] || fail "a Release build for Wear OS doesn't use R8 (AndroidLinkTool='$link_tool')."
    run build-android-release "$DOTNET" build "$APP2" -f $FRAMEWORK-android -c Release -nologo
    apks="$(find "$WORK_ABS/WatchiousOptional/bin/Release/$FRAMEWORK-android" -name '*-Signed.apk' 2>/dev/null || true)"
    [ -n "$apks" ] || fail "the Release build for Wear OS made no signed APK."
    echo "== Wear OS Release APK: $apks"
    grep -q 'Traps\.razor(2,.*warning WATCHIOUS016' "$LOGS/build-android-release.log" && ! grep -q 'Traps\.razor([13],' "$LOGS/build-android-release.log" \
        || fail "the Wear OS build doesn't warn about the one icon that an expression names (log: $LOGS/build-android-release.log)."
    grep -q 'Traps\.razor(4,.*warning WATCHIOUS039' "$LOGS/build-android-release.log" \
        || fail "the Wear OS build doesn't warn about an icon that Compose doesn't have (log: $LOGS/build-android-release.log)."
    ! grep -q 'WATCHIOUS023' "$LOGS/build-android-release.log" \
        || fail "the Wear OS build warns about a socket, which works there (log: $LOGS/build-android-release.log)."
    # The icons are classes in the app's dex files.
    icons="$(read_apk "${apks%%$'\n'*}" 'classes*.dex' | grep -aoE 'Landroidx/compose/material/icons/rounded/(Hiking|Sailing|_3dRotation)Kt;' | LC_ALL=C sort -u | tr -d '\n' || true)"
    [ "$icons" = 'Landroidx/compose/material/icons/rounded/HikingKt;Landroidx/compose/material/icons/rounded/_3dRotationKt;' ] \
        || fail "the Wear OS Release app doesn't have the two Material icons that its page names (${icons:-none})."
    echo "== Wear OS Release app: the Material icons that a page names, without an item; WATCHIOUS016 for an icon only an expression names, WATCHIOUS039 for one that doesn't exist"
    # The template's WatchiousAppIcon: the SDK's image tool drew an adaptive icon, which the manifest names.
    apk="${apks%%$'\n'*}"
    aapt2="$(find "${ANDROID_HOME:-${ANDROID_SDK_ROOT:-/nonexistent}}/build-tools" -name 'aapt2*' -type f 2>/dev/null | sort | tail -1 || true)"
    [ -n "$aapt2" ] || fail "no aapt2 in the Android SDK's build-tools, to read the Wear OS app's icon."
    icon="$("$aapt2" dump badging "$apk" | tr -d '\r' | grep -oE "application-icon-[0-9]+:'[^']*'" | head -1 || true)"
    grep -q 'mipmap-anydpi-v26/appicon\.xml' <<< "$icon" \
        || fail "the Wear OS app's icon isn't the adaptive icon its WatchiousAppIcon draws (${icon:-none})."
    echo "== Wear OS app icon: drawn from the WatchiousAppIcon ($icon)"
    "$aapt2" dump resources "$apk" | tr -d '\r' > "$LOGS/apk-resources.txt"
    titles="$(grep -A3 'string/watchious_app_title$' "$LOGS/apk-resources.txt" | sed -n 's/^ *(/(/p')"
    label="$("$aapt2" dump badging "$apk" | tr -d '\r' | grep '^application-label-pt-BR:' || true)"
    [ "$titles" = "$(printf '%s\n' '() "WatchiousOptional"' "(de) \"It's \"Watchious\" & <3\"" '(pt-rBR) "Meu app"')" ] \
        && [ "$label" = "application-label-pt-BR:'Meu app'" ] \
        || fail "the Wear OS app doesn't have its name in each language: $titles $label"
    echo "== Wear OS app: its name in each language"
    # Its shape in one color, which the host looks up by name, and which Firebase, that shows an alert itself while the app
    # isn't on the screen, finds in the manifest.
    grep -q 'drawable/watchious_notification_icon$' "$LOGS/apk-resources.txt" \
        || fail "the Wear OS app has no notification icon: the template's WatchiousAppIcon should give it one (log: $LOGS/apk-resources.txt)."
    "$aapt2" dump xmltree --file AndroidManifest.xml "$apk" | tr -d '\r' > "$LOGS/apk-manifest.txt"
    grep -q 'com\.google\.firebase\.messaging\.default_notification_icon' "$LOGS/apk-manifest.txt" \
        || fail "the Wear OS app's manifest doesn't name the notification icon for Firebase (log: $LOGS/apk-manifest.txt)."
    echo "== Wear OS notification icon: drawn from the WatchiousAppIcon"
    grep -q 'supportsRtl.*=true' "$LOGS/apk-manifest.txt" \
        || fail "the Wear OS app's manifest doesn't have the host's supportsRtl, so Android lays it out from left to right in every language (log: $LOGS/apk-manifest.txt)."
    echo "== Wear OS app: laid out from right to left in the languages that are read so"
    densities="$(sed -n '/drawable\/smoke_logo$/,/ resource /p' "$LOGS/apk-resources.txt" | grep -oE '\([a-z]+dpi\)' | sort | tr '\n' ' ')"
    [ "$densities" = '(hdpi) (xhdpi) (xxhdpi) ' ] && grep -q 'drawable/smoke_photo$' "$LOGS/apk-resources.txt" \
        || fail "the Wear OS app doesn't have its SVG for each density (${densities:-none}) or its PNG (log: $LOGS/apk-resources.txt)."
    grep -q 'warning WATCHIOUS030.*smoke_photo\.png' "$LOGS/build-android-release.log" && ! grep -q 'WATCHIOUS030.*smoke_logo' "$LOGS/build-android-release.log" \
        || fail "the Wear OS build doesn't warn about the large PNG alone (log: $LOGS/build-android-release.log)."
    echo "== Wear OS images: an SVG drawn for each density, and WATCHIOUS030 for a large PNG"
    grep -q 'Week 1' <<< "$(read_apk "$apk" 'assets/plans/week.json')" && grep -q 'raw/smoke_chime$' "$LOGS/apk-resources.txt" \
        || fail "the Wear OS app doesn't have its file of Resources/Raw as an asset, or its notification sound (log: $LOGS/apk-resources.txt)."
    echo "== Wear OS app: a file of Resources/Raw, and a notification sound"
    [ "$(read_apk "$apk" 'assets/fonts/Smoke-Regular.ttf')" = font ] || fail "the Wear OS app doesn't have its font as an asset."
    echo "== Wear OS app: a font of Resources/Fonts"
    # What the host and the optional packages need of the merged manifest, whichever Android version the .NET targets.
    # The names of C# classes have a generated package. INTERNET: .NET for Android adds it to debuggable builds only.
    # ACCESS_FINE_LOCATION: from the project's WatchiousUsageDescription Location.
    "$aapt2" dump resources "$apk" | tr -d '\r' > "$LOGS/resources.txt"
    for resource in style/Theme.Watchious drawable/watchious_splash drawable/watchious_splash_icon; do
        grep -qF "$resource" "$LOGS/resources.txt" || fail "the Wear OS Release app has no $resource for its splash screen (log: $LOGS/resources.txt)."
    done
    [ -s "$WORK_ABS/WatchiousOptional/bin/Release/$FRAMEWORK-android/mapping.txt" ] \
        || fail "the Release build for Wear OS left no mapping.txt, which docs/shipping.md points to."
    # Google Play installs the Baseline Profile from there (Watchious.Sdk.BaselineProfile.targets).
    bundle="$WORK_ABS/WatchiousOptional/bin/Release/$FRAMEWORK-android/com.companyname.watchiousoptional.aab"
    bundle_files="$(files_of_apk "$bundle")"
    for file in baseline.prof baseline.profm; do
        grep -qxF "BUNDLE-METADATA/com.android.tools.build.profiles/$file" <<< "$bundle_files" \
            || fail "the Release bundle for Wear OS has no $file, so Android won't compile Compose when it installs the app."
    done
    echo "== Wear OS Release app: a splash screen from the app icon, a Baseline Profile, and R8's mapping.txt next to the APK"
    "$aapt2" dump xmltree --file AndroidManifest.xml "$apk" | tr -d '\r' > "$LOGS/merged-manifest.txt"
    for name in android.hardware.type.watch com.google.android.wearable.standalone com.kebechet.watchious.WatchiousAppProvider \
        android.permission.{INTERNET,WAKE_LOCK,VIBRATE,POST_NOTIFICATIONS,RECEIVE_BOOT_COMPLETED} \
        android.permission.{FOREGROUND_SERVICE,FOREGROUND_SERVICE_HEALTH,ACTIVITY_RECOGNITION,BODY_SENSORS,ACCESS_FINE_LOCATION} \
        android.permission.{ACCESS_BACKGROUND_LOCATION,RECORD_AUDIO,BLUETOOTH_CONNECT,BLUETOOTH_SCAN,BLUETOOTH} \
        android.permission.health.READ_HEART_RATE com.google.android.c2dm.permission.RECEIVE \
        com.kebechet.watchious.health.WatchiousWorkoutService \
        com.kebechet.watchious.messaging.WatchiousMessagingService \
        .WatchiousJobService .WatchiousFirebaseService .WatchiousNotificationReceiver .WatchiousNotificationRestoreReceiver; do
        grep -F "$name\"" "$LOGS/merged-manifest.txt" > /dev/null \
            || fail "the Wear OS Release app's merged manifest has no $name (log: $LOGS/merged-manifest.txt)."
    done
    grep -q 'android:localeConfig' "$LOGS/merged-manifest.txt" && grep -qF 'xml/watchious_locales' "$LOGS/resources.txt" \
        || fail "the Wear OS app doesn't list its languages for the watch's settings (logs: $LOGS/merged-manifest.txt, $LOGS/resources.txt)."
    for rules in dataExtractionRules:xml/watchious_data_extraction_rules fullBackupContent:xml/watchious_backup_rules; do
        grep -qF "android:${rules%%:*}" "$LOGS/merged-manifest.txt" && grep -qF "${rules#*:}" "$LOGS/resources.txt" \
            || fail "the Wear OS app names no ${rules%%:*}, so Android backs up secure storage too (logs: $LOGS/merged-manifest.txt, $LOGS/resources.txt)."
    done
    # Only Mono needs it: https://github.com/Kebechet/Watchious/issues/377
    if [ "$FRAMEWORK" = net10.0 ] && ! grep -q 'android:extractNativeLibs.*=false' "$LOGS/merged-manifest.txt"; then
        fail "the Wear OS Release app unpacks its libraries, so it may not find its settings (log: $LOGS/merged-manifest.txt)."
    fi
    echo "== Wear OS Release app: the merged manifest has what the host and the packages need"
    ! grep -q 'WATCHIOUS013' "$LOGS/build-android-release.log" \
        || fail "the Wear OS build warns about a service whose declaration the app has (log: $LOGS/build-android-release.log)."

    # A Debug run asks the watch for its processor type and builds only that one; a stand-in for adb answers here.
    mkdir -p "$WORK_ABS/adb"
    printf '#!/bin/sh\necho armeabi-v7a\n' > "$WORK_ABS/adb/adb"
    printf '@echo armeabi-v7a\r\n' > "$WORK_ABS/adb/adb.cmd"
    chmod +x "$WORK_ABS/adb/adb"
    adb_exe=adb
    case "$(uname -s)" in MINGW*|MSYS*) adb_exe=adb.cmd ;; esac
    run_abi="$("$DOTNET" msbuild "$APP2" -nologo -t:_WatchiousBuildDeviceAbiOnly -p:TargetFramework=$FRAMEWORK-android \
        "-p:AdbToolPath=$WORK_ABS/adb" "-p:AdbToolExe=$adb_exe" -getProperty:RuntimeIdentifier,RuntimeIdentifiers,AndroidSupportedAbis | tr -d ' \r\n')"
    [ "$run_abi" = '{"Properties":{"RuntimeIdentifier":"android-arm","RuntimeIdentifiers":"","AndroidSupportedAbis":"armeabi-v7a"}}' ] \
        || fail "a Debug run on a 32-bit watch doesn't build for android-arm alone ($run_abi)."
    for target in InstallDependsOnTargets DeployToDeviceDependsOnTargets; do
        property "$APP2" "$target" -p:TargetFramework=$FRAMEWORK-android | grep _WatchiousBuildDeviceAbiOnly > /dev/null \
            || fail "a Debug run doesn't ask the watch for its processor type ($target)."
        ! property "$APP2" "$target" -p:TargetFramework=$FRAMEWORK-android -p:Configuration=Release | grep _WatchiousBuildDeviceAbiOnly > /dev/null \
            || fail "a Release build asks the watch for its processor type ($target)."
    done
    echo "== Wear OS Debug run: only the watch's processor type"
    # dotnet run's log and dotnet watch's Hot Reload: names inside .NET for Android, which an update can change.
    logcat_filter="$(property "$APP2" _AndroidRunLogcatArgs -p:TargetFramework=$FRAMEWORK-android)"
    printf '%s' "$logcat_filter" | grep -F 'Watchious:V' > /dev/null || fail "dotnet run doesn't filter the Wear OS log ($logcat_filter)."
    run hot-reload "$DOTNET" msbuild "$APP2" -nologo -t:_AndroidConfigureHotReloadEnvironment -p:TargetFramework=$FRAMEWORK-android \
        -p:_AndroidHotReloadAgentAssemblyName=Agent
    if [ "$FRAMEWORK" = net10.0 ]; then
        grep -q 'warning WATCHIOUS026' "$LOGS/hot-reload.log" || fail "no WATCHIOUS026 for Hot Reload on Mono (log: $LOGS/hot-reload.log)."
    else
        ! grep -q 'WATCHIOUS026' "$LOGS/hot-reload.log" || fail "WATCHIOUS026 for Hot Reload on CoreCLR (log: $LOGS/hot-reload.log)."
    fi
    echo "== Wear OS dotnet run: the app's own log lines, and WATCHIOUS026 where Hot Reload doesn't work"
    # A second build on top of the first, as a developer makes: .NET for Android dropped every Java resource from it
    # (https://github.com/dotnet/android/issues/11543), and an R8 app without this file crashes at start-up.
    printf '\n// A change, so that the archive is made again.\n' >> "$program"
    java_code="$(java_code_of "$apk")"
    files_of_apk "$apk" | grep '^classes\.dex' > /dev/null || fail "the Wear OS Release APK has no classes.dex."
    # And with a newer project file it lost the libraries' shrinker rules (https://github.com/dotnet/android/pull/13061).
    touch "$APP2"
    run build-android-release-again "$DOTNET" build "$APP2" -f $FRAMEWORK-android -c Release -nologo
    files_of_apk "$apk" | grep -F 'META-INF/services/kotlinx.coroutines.internal.MainDispatcherFactory' > /dev/null \
        || fail "the second Wear OS Release build lost the Java libraries' META-INF/services files, so the app would crash at start-up."
    echo "== Wear OS Release app: a second build keeps the Java libraries' resources"
    # Only C# changed, so R8 has to make the same code of the same classes and rules.
    java_code_again="$(java_code_of "$apk")"
    [ "$java_code_again" = "$java_code" ] \
        || fail "the second Wear OS Release build has other Java code than the first ($java_code_again instead of $java_code), so R8 didn't get the same shrinker rules."
    echo "== Wear OS Release app: a second build keeps the Java libraries' shrinker rules"
    # And a build that only shrinks again, as after one that failed there, lost the rules for the manifest's classes
    # (https://github.com/dotnet/android/pull/12950).
    stamps="$(find "$(dirname "$APP2")/obj/Release" -name _CompileToDalvik.stamp -print -exec touch -t 200001010000 {} ';')"
    [ -n "$stamps" ] || fail "the Wear OS Release build has no _CompileToDalvik.stamp, which this check makes old to shrink again."
    run build-android-release-shrink "$DOTNET" build "$APP2" -f $FRAMEWORK-android -c Release -nologo
    java_code_again="$(java_code_of "$apk")"
    [ "$java_code_again" = "$java_code" ] \
        || fail "a Wear OS Release build that only shrinks again has other Java code ($java_code_again instead of $java_code), so R8 didn't get the rules for the manifest's classes."
    echo "== Wear OS Release app: shrinking again keeps the manifest's classes"

    # The two problems a WatchiousAppIcon reports itself (Kebechet.Watchious.Sdk's README), each checked with its one
    # target: an icon the Wear OS manifest names too, and a second item for the platform.
    new_app WatchiousIconCheck "$TEMPLATE_HIVE" "$VERSION"
    icon_app="$WORK/WatchiousIconCheck/WatchiousIconCheck.csproj"
    manifest="$WORK_ABS/WatchiousIconCheck/Platforms/WearOS/AndroidManifest.xml"
    sed 's|<application |<application android:icon="@mipmap/own" |' "$manifest" > "$manifest.new"
    mv "$manifest.new" "$manifest"
    expect_failure icon-manifest WATCHIOUS007 \
        "$DOTNET" msbuild "$icon_app" -nologo -t:_WatchiousCheckAppIcon -p:TargetFramework=$FRAMEWORK-android
    sed 's| android:icon="@mipmap/own"||' "$manifest" > "$manifest.new"
    mv "$manifest.new" "$manifest"
    add_to_project "$WORK_ABS/WatchiousIconCheck/WatchiousIconCheck.csproj" '
  <ItemGroup>
    <WatchiousAppIcon Include="Resources/AppIcon/appicon.svg" />
  </ItemGroup>
'
    expect_failure icon-two WATCHIOUS006 \
        "$DOTNET" msbuild "$icon_app" -nologo -t:_WatchiousCheckAppIcon -p:TargetFramework=$FRAMEWORK-android
    echo "== WatchiousAppIcon: WATCHIOUS007 for an icon the manifest names too, WATCHIOUS006 for a second item"

    # An app with an icon of its own way, and only the notifications' from the SDK: a picture without a transparent part.
    new_app WatchiousNotificationIconCheck "$TEMPLATE_HIVE" "$VERSION"
    icon_app="$WORK/WatchiousNotificationIconCheck/WatchiousNotificationIconCheck.csproj"
    sed '/<WatchiousAppIcon /d' "$icon_app" > "$icon_app.new"
    mv "$icon_app.new" "$icon_app"
    printf '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 8 8"><rect width="8" height="8"/></svg>\n' \
        > "$WORK/WatchiousNotificationIconCheck/square.svg"
    add_to_project "$WORK_ABS/WatchiousNotificationIconCheck/WatchiousNotificationIconCheck.csproj" '
  <ItemGroup>
    <WatchiousNotificationIcon Include="square.svg" />
  </ItemGroup>
'
    "$DOTNET" msbuild "$icon_app" -nologo -t:_WatchiousDrawAppIcon -p:TargetFramework=$FRAMEWORK-android > "$LOGS/notification-icon.log" 2>&1 \
        || { cat "$LOGS/notification-icon.log"; fail "an app with only a WatchiousNotificationIcon doesn't draw it."; }
    grep -q 'warning WATCHIOUS027' "$LOGS/notification-icon.log" \
        || { cat "$LOGS/notification-icon.log"; fail "a WatchiousNotificationIcon without a transparent part gives no WATCHIOUS027."; }
    [ -n "$(find "$WORK/WatchiousNotificationIconCheck/obj" -name watchious_notification_icon.png)" ] \
        || fail "an app with only a WatchiousNotificationIcon has no notification icon."
    [ -z "$(find "$WORK/WatchiousNotificationIconCheck/obj" -name 'appicon*')" ] \
        || fail "an app with only a WatchiousNotificationIcon got an app icon too."
    echo "== WatchiousNotificationIcon: drawn without a WatchiousAppIcon, WATCHIOUS027 for a picture without a transparent part"

    # The Tile and the ongoing activity of docs/system-integration.md.
    wear="$WORK_ABS/MyWatchApp/Platforms/WearOS"
    mkdir -p "$wear/Resources/drawable"
    printf '<vector xmlns:android="http://schemas.android.com/apk/res/android" android:width="24dp" android:height="24dp" android:viewportWidth="24" android:viewportHeight="24"><path android:fillColor="#FFFFFF" android:pathData="M4,20L20,20L12,4Z" /></vector>\n' \
        > "$wear/Resources/drawable/steps.xml"
    for service in StepsTile TourService; do
        page_block csharp "class $service " > "$wear/$service.cs"
        grep -q "class $service " "$wear/$service.cs" || fail "docs/system-integration.md no longer has the code of $service."
    done
    add_to_project "$WORK_ABS/MyWatchApp/MyWatchApp.csproj" "$(page_block xml Xamarin.AndroidX.Wear.Tiles)"
    # And backup rules of its own, which the SDK's must not replace.
    mkdir -p "$wear/Resources/xml"
    printf '<data-extraction-rules><cloud-backup><exclude domain="file" path="mine.txt" /></cloud-backup></data-extraction-rules>\n' \
        > "$wear/Resources/xml/my_rules.xml"
    sed 's|<application |<application android:dataExtractionRules="@xml/my_rules" |' "$wear/AndroidManifest.xml" > "$wear/AndroidManifest.xml.new"
    mv "$wear/AndroidManifest.xml.new" "$wear/AndroidManifest.xml"
    run system-integration "$DOTNET" build "$WORK/MyWatchApp/MyWatchApp.csproj" -f $FRAMEWORK-android -nologo
    apk="$(find "$WORK_ABS/MyWatchApp/bin/Debug" -name '*-Signed.apk' | head -1)"
    [ -n "$apk" ] || fail "the app with the services of docs/system-integration.md has no APK."
    # Warnings about the packages' own libraries, which the app can't do anything about.
    library_warnings="$(grep -aoE 'warning (XA|NU)[0-9]+: [^[]*' "$LOGS/system-integration.log" | sort -u || true)"
    [ -z "$library_warnings" ] || fail "an app with Watchious's packages gets warnings about their libraries: $library_warnings"
    "$aapt2" dump xmltree --file AndroidManifest.xml "$apk" | tr -d '\r' > "$LOGS/system-integration-manifest.txt"
    for service in .StepsTile .TourService com.kebechet.watchious.glance.Complication_steps com.kebechet.watchious.glance.Card_steps; do
        grep -F "$service\"" "$LOGS/system-integration-manifest.txt" > /dev/null \
            || fail "the manifest has no $service of docs/system-integration.md (log: $LOGS/system-integration-manifest.txt)."
    done
    "$aapt2" dump resources "$apk" | tr -d '\r' | grep -F watchious_card_steps_preview > /dev/null \
        || fail "the build didn't draw the picture of the card of docs/system-integration.md for the watch's list of Tiles."
    echo "== docs/system-integration.md: its complication, card, Tile, ongoing activity and handler compile, and are in the manifest"
    intents="$(find "$WORK_ABS/MyWatchApp/obj/Debug" -name AppIntents.g.swift | head -1)"
    [ -n "$intents" ] && grep -q 'struct AppIntent_add_steps: AppIntent' "$intents" && grep -q 'struct AppIntent_show_week: AppIntent' "$intents" \
        && grep -qF '"Add steps in \(.applicationName)", "Add 100 steps in \(.applicationName)"' "$intents" \
        || fail "the build wrote no Swift for the app intents of docs/system-integration.md (${intents:-none})."
    expect_failure watchious045 'error WATCHIOUS045: Watchious: The phrase "Add steps" of the WatchiousAppIntent add_steps needs {app} once' \
        "$DOTNET" msbuild "$WORK/MyWatchApp/MyWatchApp.csproj" -nologo -t:_WatchiousWriteAppIntents -p:TargetFramework=$FRAMEWORK-android -p:PhraseOfTheTest=true
    echo "== docs/system-integration.md: the build writes the Swift of its app intents, and WATCHIOUS045 for a phrase without the app's name"
    controls="$(find "$WORK_ABS/MyWatchApp/obj/Debug" -name ControlIntents.g.swift | head -1)"
    [ -n "$controls" ] && grep -qF 'await openWatchiousControl("/week")' "$controls" && grep -qF 'await setWatchiousControl("reminders", isOn: value)' "$controls" \
        || fail "the build wrote no Swift for the controls of docs/system-integration.md (${controls:-none})."
    expect_failure watchious046 'error WATCHIOUS046: Watchious: The WatchiousControlWidget week needs one of these: ' \
        "$DOTNET" msbuild "$WORK/MyWatchApp/MyWatchApp.csproj" -nologo -t:_WatchiousCheckControls -p:TargetFramework=$FRAMEWORK-android -p:ControlOfTheTest=true
    echo "== docs/system-integration.md: the build writes the Swift of its controls, and WATCHIOUS046 for one that does nothing"
    # The build got past Google's validator, or there would be no face and no token.
    face="$WORK_ABS/watch-face.apk"
    read_apk "$apk" assets/default_watchface.apk > "$face" && [ -s "$face" ] \
        && grep -qF 'com.google.android.wearable.marketplace.DEFAULT_WATCHFACE_VALIDATION_TOKEN"' "$LOGS/system-integration-manifest.txt" \
        && grep -qF 'com.google.wear.permission.PUSH_WATCH_FACES"' "$LOGS/system-integration-manifest.txt" \
        && grep -qF 'com.kebechet.watchious.glance.WatchiousWatchFace"' "$LOGS/system-integration-manifest.txt" \
        || fail "the app doesn't have the watch face of docs/system-integration.md (log: $LOGS/system-integration-manifest.txt)."
    "$aapt2" dump badging "$face" | tr -d '\r' > "$LOGS/watch-face.txt"
    grep -qF "package: name='com.companyname.mywatchapp.watchfacepush.watchious'" "$LOGS/watch-face.txt" && grep -qF "application-label:'Steps'" "$LOGS/watch-face.txt" \
        || fail "the watch face of docs/system-integration.md has another name or title (log: $LOGS/watch-face.txt)."
    read_apk "$face" res/raw/watchface.xml | grep -F 'com.companyname.mywatchapp/com.kebechet.watchious.glance.Complication_steps' > /dev/null \
        || fail "the watch face of docs/system-integration.md doesn't show the app's complication."
    expect_failure watchious047 'error WATCHIOUS047: ' \
        "$DOTNET" msbuild "$WORK/MyWatchApp/MyWatchApp.csproj" -nologo -t:_WatchiousBuildWatchFace -p:TargetFramework=$FRAMEWORK-android -p:FaceOfTheTest=true
    grep -qE 'watchface\.xml\([0-9]+(,[0-9]+)?\): error WATCHIOUS047: ' "$LOGS/watchious047.log" \
        || fail "WATCHIOUS047 doesn't name the line of the watch face (log: $LOGS/watchious047.log)."
    echo "== docs/system-integration.md: its watch face is in the app, with its complication, and WATCHIOUS047 for a type that the complication doesn't have"
    grep -q 'MapPage\.razor(5,.*warning WATCHIOUS013: Map\.IsShowingUser' "$LOGS/system-integration.log" \
        && grep -q 'warning WATCHIOUS044' "$LOGS/system-integration.log" \
        || fail "the build doesn't warn about a map that shows the user without the location's text, or about its missing key (log: $LOGS/system-integration.log)."
    grep -qF 'com.kebechet.watchious.WatchiousRecordingService"' "$LOGS/system-integration-manifest.txt" \
        && grep -qF 'android.permission.FOREGROUND_SERVICE_MICROPHONE"' "$LOGS/system-integration-manifest.txt" \
        && ! grep -q 'MemoPage\.razor(' "$LOGS/system-integration.log" \
        || fail "WatchiousBackgroundRecording doesn't give the app its service, or the build warns about it (logs: $LOGS/system-integration-manifest.txt, $LOGS/system-integration.log)."
    echo "== WatchiousBackgroundRecording: the service of a recording that goes on with the wrist down"
    grep -qF 'com.kebechet.watchious.media.WatchiousMediaService"' "$LOGS/system-integration-manifest.txt" \
        && grep -qF 'android.permission.FOREGROUND_SERVICE_MEDIA_PLAYBACK"' "$LOGS/system-integration-manifest.txt" \
        || fail "Kebechet.Watchious.Media doesn't give the app its service for music with the screen off (log: $LOGS/system-integration-manifest.txt)."
    echo "== Kebechet.Watchious.Media: the service of music that goes on with the screen off"
    grep -q 'com\.google\.android\.gms\.version' "$LOGS/system-integration-manifest.txt" && ! grep -q 'com\.google\.android\.geo\.API_KEY' "$LOGS/system-integration-manifest.txt" \
        || fail "the app with a map doesn't have Google's library, or has a key that nobody gave it (log: $LOGS/system-integration-manifest.txt)."
    # What a run asks the watch for, from a stand-in for adb: an app starts only on a watch.
    mkdir -p "$WORK_ABS/adb-show"
    printf '#!/bin/sh\necho "$*" >> "%s"\necho 42\n' "$WORK_ABS/adb-show/asked.txt" > "$WORK_ABS/adb-show/adb"
    printf '@echo %%*>> "%%~dp0asked.txt"\r\n@echo 42\r\n' > "$WORK_ABS/adb-show/adb.cmd"
    chmod +x "$WORK_ABS/adb-show/adb"
    adb_exe=adb
    case "$(uname -s)" in MINGW*|MSYS*) adb_exe=adb.cmd ;; esac
    run show-on-watch "$DOTNET" msbuild "$WORK/MyWatchApp/MyWatchApp.csproj" -nologo -p:TargetFramework=$FRAMEWORK-android \
        "-t:_WatchiousNoteRunStart;_WatchiousShowOnWatch" "-p:AdbToolPath=$WORK_ABS/adb-show" "-p:AdbToolExe=$adb_exe" \
        -p:WatchiousShowTile=steps -p:WatchiousShowComplication=steps -p:WatchiousComplicationSlot=2
    asked="$(tr -d '"\r' < "$WORK_ABS/adb-show/asked.txt" | sed 's/.*sh -s //;s/ *$//')"
    [ "$asked" = "$(printf 'time\ncomplication com.companyname.mywatchapp steps 42 2 ShortText\ntile com.companyname.mywatchapp steps 42')" ] \
        || fail "a run with WatchiousShowTile and WatchiousShowComplication doesn't ask the watch for them ($asked; log: $LOGS/show-on-watch.log)."
    echo "== a run asks the watch to show the Tile and the complication"
    merged="$(find "$WORK_ABS/MyWatchApp/obj/Debug" -path '*/android/AndroidManifest.xml' | head -1)"
    grep -qF 'android:dataExtractionRules="@xml/my_rules"' "$merged" && grep -qF 'android:fullBackupContent="@xml/watchious_backup_rules"' "$merged" \
        || fail "an app with backup rules of its own doesn't keep them ($merged)."
    echo "== An app keeps its own backup rules"
    # After the checks of the merged manifest, which writing the overlay again removes.
    for key in none made-up-key; do
        run "maps-key-$key" "$DOTNET" msbuild "$WORK/MyWatchApp/MyWatchApp.csproj" -nologo -p:TargetFramework=$FRAMEWORK-android \
            -t:_WatchiousWriteManifestOverlay "-p:WatchiousGoogleMapsKey=$key"
        ! grep -q 'WATCHIOUS044' "$LOGS/maps-key-$key.log" || fail "the build warns about a missing key for the map although it has \"$key\" (log: $LOGS/maps-key-$key.log)."
        overlay="$(find "$WORK_ABS/MyWatchApp/obj/Debug" -name 'Watchious.Declarations.AndroidManifest.xml' | head -1)"
        found="$(grep -o 'com\.google\.android\.geo\.API_KEY" android:value="[^"]*"' "$overlay" || true)"
        [ "$found" = "$([ "$key" = none ] || printf 'com.google.android.geo.API_KEY" android:value="%s"' "$key")" ] \
            || fail "WatchiousGoogleMapsKey=$key gives the manifest \"$found\" ($overlay)."
    done
    echo "== A map: the warnings for its key and for the user's location, and the key in the manifest"

    # C# that fails only on an Apple Watch is reported in the other builds too, and a possible null fails them.
    new_app WatchiousWatchOnly "$TEMPLATE_HIVE" "$VERSION"
    cat > "$WORK_ABS/WatchiousWatchOnly/WatchOnly.cs" <<'EOF'
namespace WatchiousWatchOnly;

public sealed record Goal(int Steps);

public static class WatchOnly
{
    public static Goal? Read(string json) => System.Text.Json.JsonSerializer.Deserialize<Goal>(json);
}
EOF
    for framework in "$FRAMEWORK" "$FRAMEWORK-android"; do
        run "watch-only-$framework" "$DOTNET" build "$WORK/WatchiousWatchOnly/WatchiousWatchOnly.csproj" -f "$framework" -nologo
        for code in IL2026 IL3050; do
            grep -q "WatchOnly.cs.*warning $code" "$LOGS/watch-only-$framework.log" \
                || fail "a $framework build doesn't report JSON without a context ($code, log: $LOGS/watch-only-$framework.log)."
        done
    done
    # What Razor lets through, although the page could never be drawn.
    cat > "$WORK_ABS/WatchiousWatchOnly/UnknownNames.razor" <<'EOF'
@page "/unknown"

<Image Source="logo" Width="40" />
<Button>Save</Button>
<Apple.Gauge Value="0.4" />
<div><Label>Hello</Label></div>
EOF
    expect_failure unknown-names "error WATCHIOUS037: Image has no parameter 'Width'. Did you mean 'WidthRequest'?" \
        "$DOTNET" build "$WORK/WatchiousWatchOnly/WatchiousWatchOnly.csproj" -f $FRAMEWORK -nologo
    for message in "(4,2): error WATCHIOUS037: Button has no content of its own" "(5,2): error WATCHIOUS037: There is no control 'Apple.Gauge'" \
        "(6,2): warning WATCHIOUS038: A watch has no view for the HTML element <div>"; do
        grep -qF "UnknownNames.razor$message" "$LOGS/unknown-names.log" || fail "the build doesn't report $message (log: $LOGS/unknown-names.log)."
    done
    printf '@page "/unknown"\n\n<Label>Known</Label>\n' > "$WORK_ABS/WatchiousWatchOnly/UnknownNames.razor"
    echo "== a control, a parameter and a content that don't exist are errors in the .razor file, HTML is a warning"

    printf 'namespace WatchiousWatchOnly;\n\npublic static class Null\n{\n    public static int Length(string? text) => text.Length;\n}\n' \
        > "$WORK_ABS/WatchiousWatchOnly/Null.cs"
    expect_failure watch-only-null 'error CS8602' \
        "$DOTNET" build "$WORK/WatchiousWatchOnly/WatchiousWatchOnly.csproj" -f $FRAMEWORK -nologo
    echo "== C# that fails only on an Apple Watch: IL2026 and IL3050 in the preview and Wear OS builds, a possible null is an error"
else
    # WATCHIOUS011 (Kebechet.Watchious.Sdk's README) instead of NETSDK1135, with this .NET for iOS made too old for a watch
    # app, and with a .NET SDK that is newer than the app's .NET. Only the check then: a restore would look for that SDK's
    # workloads.
    sdk_version=10.0.404
    newer_sdk_version=11.0.100
    [ "$FRAMEWORK" = net10.0 ] || { sdk_version=11.0.100; newer_sdk_version=12.0.100; }
    expect_failure ios-too-old "$sdk_version or newer and its workloads" \
        "$DOTNET" build "$APP2" -f $FRAMEWORK-watchos -nologo -p:WatchiousMinimumWatchOSVersion=99.0
    expect_failure ios-too-old-new-sdk 'error WATCHIOUS011' \
        "$DOTNET" msbuild "$APP2" -nologo -t:_WatchiousCheckIOSPlatformVersion -p:TargetFramework=$FRAMEWORK-watchos \
        -p:WatchiousMinimumWatchOSVersion=99.0 -p:NETCoreSdkVersion=$newer_sdk_version
    echo "== WATCHIOUS011: an error that says what to do for a .NET for iOS that is too old"
    # WATCHIOUS003 (Kebechet.Watchious.Sdk's README), with this .NET for iOS made an untested version.
    run watchious003-untested "$DOTNET" msbuild "$APP2" -nologo -t:_WatchiousCheckIOSSdkVersion -p:TargetFramework=$FRAMEWORK-watchos \
        -p:WatchiousTestedIOSSdkVersions=0.0.0
    grep -q 'warning WATCHIOUS003' "$LOGS/watchious003-untested.log" \
        || fail "an untested .NET for iOS version builds without the warning WATCHIOUS003."
    echo "== WATCHIOUS003: a warning for an untested .NET for iOS version"
    # What the Health package needs and the project doesn't declare yet.
    expect_failure health-declarations 'WATCHIOUS012: Watchious: Kebechet.Watchious.Health needs <WatchiousUsageDescription Include="HealthRead"' \
        "$DOTNET" msbuild "$APP2" -nologo -t:_WatchiousWriteDeclarations -p:TargetFramework=$FRAMEWORK-watchos
    grep -qF '<WatchiousEntitlement Include="HealthKit" />' "$LOGS/health-declarations.log" \
        || fail "WATCHIOUS012 doesn't name the missing HealthKit entitlement (log: $LOGS/health-declarations.log)."
    add_to_project "$WORK_ABS/WatchiousOptional/WatchiousOptional.csproj" '
  <ItemGroup>
    <WatchiousUsageDescription Include="HealthRead" Text="From the project." />
    <WatchiousUsageDescription Include="HealthWrite" Text="Saves your workouts." />
    <WatchiousEntitlement Include="HealthKit" />
  </ItemGroup>
'
    # The app's own Info.plist, whose keys win over the project's and whose background modes come with the packages'.
    mkdir -p "$WORK_ABS/WatchiousOptional/Platforms/watchOS"
    cat > "$WORK_ABS/WatchiousOptional/Platforms/watchOS/Info.plist" <<'EOF'
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
    <key>NSHealthShareUsageDescription</key>
    <string>From the Info.plist.</string>
    <key>UIBackgroundModes</key>
    <array>
        <string>location</string>
    </array>
</dict>
</plist>
EOF
    # The app's own privacy manifest, with another reason for UserDefaults than the SDK's (merge-privacy-manifest.py).
    cat > "$WORK_ABS/WatchiousOptional/Platforms/watchOS/PrivacyInfo.xcprivacy" <<'EOF'
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
    <key>NSPrivacyTracking</key>
    <false/>
    <key>NSPrivacyAccessedAPITypes</key>
    <array>
        <dict>
            <key>NSPrivacyAccessedAPIType</key>
            <string>NSPrivacyAccessedAPICategoryUserDefaults</string>
            <key>NSPrivacyAccessedAPITypeReasons</key>
            <array>
                <string>1C8F.1</string>
            </array>
        </dict>
    </array>
</dict>
</plist>
EOF
    # The widget of docs/system-integration.md, in the App Group that watch-ipa.sh's profiles allow.
    apple="$WORK_ABS/WatchiousOptional/Platforms/watchOS"
    app_group="group.$(property "$APP2" ApplicationId -p:TargetFramework=$FRAMEWORK-watchos)"
    mkdir -p "$apple/Widgets"
    page_block swift '@main' | sed "s/group\.com\.example\.myapp/$app_group/" > "$apple/Widgets/StepsWidget.swift"
    page_block swift '@_cdecl("steps_widget_show")' | sed "s/group\.com\.example\.myapp/$app_group/" > "$apple/StepsWidget.swift"
    page_block csharp 'class StepsWidget' > "$apple/StepsWidget.cs"
    page_block xml application-groups | sed "s/group\.com\.example\.myapp/$app_group/" > "$apple/Entitlements.plist"
    cp "$apple/Entitlements.plist" "$apple/Widgets/"
    cp "$apple/PrivacyInfo.xcprivacy" "$apple/Widgets/"
    for file in Widgets/StepsWidget.swift StepsWidget.swift Entitlements.plist; do
        grep -q "$app_group" "$apple/$file" || fail "docs/system-integration.md no longer has the widget's $file."
    done
    grep -q 'steps_widget_show' "$apple/StepsWidget.cs" || fail "docs/system-integration.md no longer has the widget's StepsWidget.cs."
    add_to_project "$WORK_ABS/WatchiousOptional/WatchiousOptional.csproj" "$(page_block xml '<WatchiousWatchOSExtension ')"
    add_to_project "$WORK_ABS/WatchiousOptional/WatchiousOptional.csproj" "$(page_block xml '<WatchiousLiveActivityRoute>')"
    # A call that isn't trimmed away, so that the linker has to find the Swift function.
    printf 'internal static class ShownByTheTest\n{\n    [System.Runtime.CompilerServices.ModuleInitializer]\n    internal static void Show() => MyWatchApp.StepsWidget.Show(4200);\n}\n' \
        > "$apple/ShownByTheTest.cs"
    run build-watchos "$DOTNET" build "$APP2" -f $FRAMEWORK-watchos -nologo
    ! grep -q 'WATCHIOUS003' "$LOGS/build-watchos.log" \
        || fail "the watchOS build reports WATCHIOUS003 for a tested .NET for iOS version (log: $LOGS/build-watchos.log)."
    # What .NET for iOS says about an iPhone app. Its warnings have no code, so an app can't silence them.
    iphone_warnings="$(grep -aoE ': warning : [^[]*' "$LOGS/build-watchos.log" | sort -u || true)"
    [ -z "$iphone_warnings" ] || fail "a watch app gets warnings that are meant for an iPhone app: $iphone_warnings"
    # A .NET for iOS without a function that the start-up needs, made by a start-up that needs one more.
    host_dir="$("$DOTNET" msbuild "$APP2" -nologo -getProperty:WatchiousWatchOSHostDirectory -p:TargetFramework=$FRAMEWORK-watchos)"
    mkdir -p "$WORK_ABS/changed-host"
    cp "$host_dir"* "$WORK_ABS/changed-host/"
    sed -e 's|^void xamarin_initialize(void);|& void xamarin_not_there(void);|' -e 's|^    xamarin_initialize();|& xamarin_not_there();|' \
        "${host_dir}StartRuntime.c" > "$WORK_ABS/changed-host/StartRuntime.c"
    expect_failure watchious003-missing "doesn't have xamarin_not_there, which a watch app calls to start" \
        "$DOTNET" build "$APP2" -f $FRAMEWORK-watchos -nologo "-p:WatchiousWatchOSHostDirectory=$WORK_ABS/changed-host/"
    grep -q 'error WATCHIOUS003' "$LOGS/watchious003-missing.log" || fail "a missing start-up function has no code WATCHIOUS003."
    echo "== WATCHIOUS003: an error that names a missing start-up function"
    # A .NET for iOS with the function that .NET 12 gets for a host. The app starts it only through that one then, so a library
    # with nothing else is enough.
    tools_dir="$("$DOTNET" msbuild "$APP2" -nologo -getProperty:WatchiousToolsDirectory -p:TargetFramework=$FRAMEWORK-watchos)"
    mkdir -p "$WORK_ABS/dotnet-host"
    printf 'int dotnet_host_initialize(unsigned version, const char *path) { return 0; }\n' > "$WORK_ABS/dotnet-host/host.c"
    xcrun --sdk watchsimulator clang -target arm64-apple-watchos27.0-simulator -c "$WORK_ABS/dotnet-host/host.c" -o "$WORK_ABS/dotnet-host/host.o"
    missing="$(bash "${tools_dir}check-start-up-functions.sh" "${host_dir%/}" watchsimulator 27.0 "$WORK_ABS/dotnet-host/StartRuntime.o" \
        "$WORK_ABS/dotnet-host/host.o")"
    [ -z "$missing" ] || fail "with dotnet_host_initialize in .NET for iOS a watch app still needs $missing to start."
    [ "$(xcrun nm -uj "$WORK_ABS/dotnet-host/StartRuntime.o")" = _dotnet_host_initialize ] \
        || fail "a watch app doesn't start .NET for iOS through dotnet_host_initialize, although it is there."
    echo "== a .NET for iOS with a function for a host is started through it"
    host_message="compiling the watch app's SwiftUI host"
    # Two static libraries with the same file name, as two packages can bring them. Nothing uses the first one's category, so it is only
    # there because of ForceLoad, and swiftc doesn't know the second one's first flag. Only in this build, as the size budget is for the
    # app without them.
    native="$WORK_ABS/WatchiousOptional/native"
    mkdir -p "$native/one" "$native/two"
    printf '#import <Foundation/Foundation.h>\n@interface NSString (Smoke)\n- (void)smokeOfTheFirstLibrary;\n@end\n@implementation NSString (Smoke)\n- (void)smokeOfTheFirstLibrary {}\n@end\n' \
        > "$native/one/smoke.m"
    printf 'const char *smoke_of_the_test(void) { return "smoke of the second library"; }\n' > "$native/two/smoke.c"
    for source in "$native/one/smoke.m" "$native/two/smoke.c"; do
        xcrun --sdk iphonesimulator clang -target arm64-apple-ios17.0-simulator -c "$source" -o "${source%.*}.o"
        xcrun libtool -static -o "$(dirname "$source")/libsmoke.a" "${source%.*}.o" 2> /dev/null
    done
    add_to_project "$WORK_ABS/WatchiousOptional/WatchiousOptional.csproj" '
  <PropertyGroup Condition="'"'\$(LibrariesOfTheTest)' == 'true'"'">
    <DefineConstants>$(DefineConstants);LIBRARIES_OF_THE_TEST</DefineConstants>
  </PropertyGroup>
  <ItemGroup Condition="'"'\$(LibrariesOfTheTest)' == 'true'"'">
    <NativeReference Include="native/one/libsmoke.a" Kind="Static" ForceLoad="true" Frameworks="EventKit" WeakFrameworks="Contacts" />
    <NativeReference Include="native/two/libsmoke.a" Kind="Static" LinkerFlags="-headerpad_max_install_names -lxml2" />
  </ItemGroup>
'
    cat > "$WORK_ABS/WatchiousOptional/ChangedByTheTest.cs" <<'EOF'
internal static class ChangedByTheTest
{
#if LIBRARIES_OF_THE_TEST
    [System.Runtime.InteropServices.DllImport("__Internal")]
    private static extern nint smoke_of_the_test();

    [System.Runtime.CompilerServices.ModuleInitializer]
    internal static void Call() => smoke_of_the_test();
#endif
}
EOF
    run rebuild-watchos "$DOTNET" build "$APP2" -f $FRAMEWORK-watchos -nologo -p:LibrariesOfTheTest=true
    grep -q "$host_message" "$LOGS/build-watchos.log" && ! grep -q "$host_message" "$LOGS/rebuild-watchos.log" \
        || fail "a change of C# alone compiles the SwiftUI host again (logs: $LOGS/build-watchos.log, $LOGS/rebuild-watchos.log)."
    echo "== a change of C# alone links the SwiftUI host that is already compiled"
    extension_message="compiling the extension Widgets"
    grep -q "$extension_message" "$LOGS/build-watchos.log" && ! grep -q "$extension_message" "$LOGS/rebuild-watchos.log" \
        || fail "a change of C# alone compiles the widget extension again (logs: $LOGS/build-watchos.log, $LOGS/rebuild-watchos.log)."
    echo "== a change of C# alone keeps the widget extension that is already compiled"
    # dotnet run's devices: .NET for iOS alone would list iPhones and iPads.
    run list-devices "$DOTNET" run --project "$APP2" -f $FRAMEWORK-watchos --list-devices
    grep -q '(Simulator' "$LOGS/list-devices.log" && ! grep -qE 'iPhone|iPad' "$LOGS/list-devices.log" \
        || fail "dotnet run doesn't list the watch simulators, or lists iPhones and iPads (log: $LOGS/list-devices.log)."
    echo "== dotnet run --list-devices: the watch simulators"
    # What dotnet run calls before it starts the app: from .NET for iOS 27.3 on, .NET for iOS would install an iPhone app here.
    run deploy-to-device "$DOTNET" msbuild "$APP2" -nologo -t:DeployToDevice -p:TargetFramework=$FRAMEWORK-watchos
    ! grep -q mlaunch "$LOGS/deploy-to-device.log" || fail "dotnet run installs a watch app as an iPhone app (log: $LOGS/deploy-to-device.log)."
    # .NET for iOS copies Content into the app, and the Razor SDK makes each page Content unless the SDK says otherwise.
    ! grep -q 'would result in a file outside of the app bundle' "$LOGS/build-watchos.log" \
        || fail "the watchOS build tried to put the app's .razor files into the app bundle (log: $LOGS/build-watchos.log)."
    linked="$(find "$WORK_ABS/WatchiousOptional/obj" -path "*$FRAMEWORK-watchos*" -name host-sources.txt 2>/dev/null | head -1)"
    [ -n "$linked" ] || fail "the watchOS build wrote no host-sources.txt: the watch app wasn't linked."
    grep -q 'HealthKitWorkout\.swift' "$linked" && grep -q 'WatchConnectivity\.swift' "$linked" && grep -q 'Push\.swift' "$linked" \
        || fail "the watchOS host was linked without the Health, Messaging and Push Swift ($linked)."
    app_bundle="$(find "$WORK_ABS/WatchiousOptional/bin" -path "*$FRAMEWORK-watchos*" -name '*.app' -type d 2>/dev/null | head -1)"
    [ -n "$app_bundle" ] || fail "the watchOS build made no .app."
    echo "== watchOS simulator app: $app_bundle"
    executable="$app_bundle/$(plutil -extract CFBundleExecutable raw "$app_bundle/Info.plist")"
    linked_libraries="$(otool -L "$executable")"
    grep -qa smokeOfTheFirstLibrary "$executable" && grep -qa 'smoke of the second library' "$executable" \
        && grep 'EventKit\.framework' <<< "$linked_libraries" | grep -v weak > /dev/null \
        && grep 'Contacts\.framework.*weak' <<< "$linked_libraries" > /dev/null && grep libxml2 <<< "$linked_libraries" > /dev/null \
        || fail "the watchOS app doesn't have both static libraries with their settings (log: $LOGS/rebuild-watchos.log): $linked_libraries"
    echo "== watchOS: two static libraries with the same file name, with the settings of their NativeReference items"
    widgets="$app_bundle/PlugIns/Widgets.appex"
    [ -x "$widgets/Widgets" ] && [ -f "$widgets/PrivacyInfo.xcprivacy" ] \
        && [ "$(plutil -extract CFBundleIdentifier raw "$widgets/Info.plist")" = "$(plutil -extract CFBundleIdentifier raw "$app_bundle/Info.plist").Widgets" ] \
        && codesign --verify --strict "$widgets" && codesign --verify --strict "$app_bundle" \
        || fail "the watchOS app doesn't have the signed widget extension of docs/system-integration.md: $(ls "$app_bundle/PlugIns" 2>&1)"
    echo "== docs/system-integration.md: its widget compiles, and is in the watchOS app"
    # Its complication and its card are in another app. Building the whole of that one would take minutes more. It gets a widget that the
    # user configures too, for which the watch needs App Intents metadata.
    mkdir -p "$WORK_ABS/MyWatchApp/Platforms/watchOS/City"
    cat > "$WORK_ABS/MyWatchApp/Platforms/watchOS/City/CityWidget.swift" <<'EOF_WIDGET'
import AppIntents
import SwiftUI
import WidgetKit

struct SelectCity: WidgetConfigurationIntent {
    static let title: LocalizedStringResource = "Select a city"
    @Parameter(title: "City", default: "Bratislava") var city: String
}

struct CityEntry: TimelineEntry {
    let date: Date
    let city: String
}

struct CityProvider: AppIntentTimelineProvider {
    func placeholder(in context: Context) -> CityEntry { CityEntry(date: .now, city: "-") }
    func snapshot(for configuration: SelectCity, in context: Context) async -> CityEntry { CityEntry(date: .now, city: configuration.city) }
    func timeline(for configuration: SelectCity, in context: Context) async -> Timeline<CityEntry> {
        Timeline(entries: [await snapshot(for: configuration, in: context)], policy: .never)
    }
    func recommendations() -> [AppIntentRecommendation<SelectCity>] { [AppIntentRecommendation(intent: SelectCity(), description: "Bratislava")] }
}

@main
struct CityWidget: Widget {
    var body: some WidgetConfiguration {
        AppIntentConfiguration(kind: "city", intent: SelectCity.self, provider: CityProvider()) { entry in
            Text(entry.city).containerBackground(.blue, for: .widget)
        }
    }
}
EOF_WIDGET
    add_to_project "$WORK_ABS/MyWatchApp/MyWatchApp.csproj" '
  <ItemGroup>
    <WatchiousWatchOSExtension Include="Platforms/watchOS/City" />
  </ItemGroup>'
    run glance-watchos "$DOTNET" build "$WORK/MyWatchApp/MyWatchApp.csproj" -f $FRAMEWORK-watchos -t:_WatchiousBuildExtensions -nologo
    glance="$(find "$WORK_ABS/MyWatchApp/obj" -name 'Glance.appex' -type d | head -1)"
    [ -n "$glance" ] && [ -x "$glance/Glance" ] \
        && [ "$(plutil -convert json -o - "$glance/en.lproj/Localizable.strings" | tr ',' '\n' | grep -cE '"(complications|cards)\.steps\.title" ?: ?"Steps"')" = 2 ] \
        || fail "the complication and the card of docs/system-integration.md have no widget extension for watchOS (log: $LOGS/glance-watchos.log): $(ls -R "$glance" 2>&1)"
    echo "== docs/system-integration.md: the build writes and compiles the widget extension of its complication and its card"
    for control in ControlIntent_week ControlIntent_reminders add_steps; do
        grep -qF "\"$control\"" "$glance/Metadata.appintents/extract.actionsdata" \
            || fail "the widget extension has no App Intents metadata for the control $control of docs/system-integration.md (log: $LOGS/glance-watchos.log): $(ls -R "$glance" 2>&1)"
    done
    echo "== docs/system-integration.md: its controls are in the extension, with their App Intents metadata"
    city="$(find "$WORK_ABS/MyWatchApp/obj" -name 'City.appex' -type d | head -1)"
    grep -q SelectCity "$city/Metadata.appintents/extract.actionsdata" \
        || fail "the extension with a widget that the user configures has no App Intents metadata (log: $LOGS/glance-watchos.log): $(ls -R "$city" 2>&1)"
    echo "== a widget that the user configures: its extension has the App Intents metadata"
    xcrun assetutil --info "$app_bundle/Assets.car" 2>/dev/null | grep '"Name" : "AppIcon"' > /dev/null \
        || fail "the watchOS app's Assets.car has no AppIcon: the template's WatchiousAppIcon wasn't drawn."
    echo "== watchOS app icon: drawn from the WatchiousAppIcon"
    [ "$(sips -g pixelWidth "$app_bundle/smoke_logo@2x.png" | awk '/pixelWidth/ { print $2 }')" = 80 ] && [ -f "$app_bundle/smoke_photo.png" ] \
        || fail "the watchOS app doesn't have its SVG in 80 pixels or its PNG: $(ls "$app_bundle")"
    echo "== watchOS images: an SVG drawn for the watch, next to a PNG"
    [ -f "$app_bundle/plans/week.json" ] || fail "the watchOS app doesn't have its file of Resources/Raw: $(ls "$app_bundle")"
    simulation_files="$(find "$app_bundle" -name '*.gpx' -o -name 'phone.json' -o -name 'launchSettings.json')"
    [ -z "$simulation_files" ] || fail "the watchOS app has files that are only for the preview: $simulation_files"
    echo "== watchOS app: a file of Resources/Raw"
    [ -f "$app_bundle/Smoke-Regular.ttf" ] || fail "the watchOS app doesn't have its font: $(ls "$app_bundle")"
    echo "== watchOS app: a font of Resources/Fonts"
    info_plist="$app_bundle/Info.plist"
    ui_modes="$(plutil -extract UIBackgroundModes json -o - "$info_plist" | tr -d '[]"' | tr ',' '\n' | sort | tr '\n' ' ')"
    [ "$(plutil -extract WKBackgroundModes json -o - "$info_plist")" = '["workout-processing"]' ] && [ "$ui_modes" = 'audio location remote-notification ' ] \
        || fail "the watchOS app's Info.plist doesn't have its own background mode and those of the Health and Push packages ($ui_modes)."
    [ "$(plutil -extract NSLocationWhenInUseUsageDescription raw "$info_plist")" = 'Shows where you are; "near" & far, 50 % of it.' ] \
        && [ "$(plutil -extract NSHealthUpdateUsageDescription raw "$info_plist")" = 'Saves your workouts.' ] \
        && [ "$(plutil -extract NSHealthShareUsageDescription raw "$info_plist")" = 'From the Info.plist.' ] \
        && [ "$(plutil -extract NSMicrophoneUsageDescription raw "$info_plist")" = 'Asked for through IPermissions.' ] \
        || fail "the watchOS app's Info.plist doesn't have the project's usage descriptions, or they replaced the app's own."
    echo "== watchOS app: usage descriptions and background modes from the project, the packages and the app's own Info.plist"
    [ "$(plutil -extract WKSupportsLiveActivityLaunchAttributeTypes json -o - "$info_plist")" = '[]' ] \
        && [ "$(plutil -extract WatchiousLiveActivityRoute raw "$info_plist")" = /workout ] \
        || fail "the watchOS app's Info.plist doesn't have the page for the Live Activities of docs/system-integration.md: $(plutil -p "$info_plist")"
    echo "== docs/system-integration.md: a tap on a Live Activity opens the watch app"
    [ "$(plutil -extract CFBundleLocalizations json -o - "$info_plist")" = '["en","de","pt-BR"]' ] \
        && [ "$(plutil -extract CFBundleDevelopmentRegion raw "$info_plist")" = en ] \
        && [ "$(plutil -extract CFBundleDisplayName raw "$app_bundle/de.lproj/InfoPlist.strings")" = "It's \"Watchious\" & <3" ] \
        && [ "$(plutil -extract CFBundleName raw "$app_bundle/de.lproj/InfoPlist.strings")" = "It's \"Watchious\" & <3" ] \
        && [ "$(plutil -extract NSLocationWhenInUseUsageDescription raw "$app_bundle/de.lproj/InfoPlist.strings")" = 'Zeigt, wo du bist.' ] \
        && [ "$(plutil -extract CFBundleDisplayName raw "$app_bundle/pt-BR.lproj/InfoPlist.strings")" = 'Meu app' ] \
        || fail "the watchOS app doesn't have its languages with its name and usage descriptions: $(plutil -p "$info_plist"; ls "$app_bundle")"
    echo "== watchOS app: its languages, with its name and usage descriptions"
    grep -q 'warning WATCHIOUS013: IPushNotifications' "$LOGS/build-watchos.log" && ! grep -q 'WATCHIOUS013: IGeolocation' "$LOGS/build-watchos.log" \
        || fail "the watchOS build doesn't warn about push without its entitlement alone (log: $LOGS/build-watchos.log)."
    echo "== WATCHIOUS013: a warning for push notifications without their entitlement"
    grep -q 'Traps\.razor(.*warning WATCHIOUS023: ClientWebSocket' "$LOGS/build-watchos.log" && ! grep -q 'WATCHIOUS016\|WATCHIOUS039' "$LOGS/build-watchos.log" \
        || fail "the watchOS build doesn't warn about a socket, or warns about a Material icon (log: $LOGS/build-watchos.log)."
    echo "== WATCHIOUS023: a warning for a socket"
    # What App Store Connect reads: https://developer.apple.com/documentation/bundleresources/describing-use-of-required-reason-api
    reasons="$(plutil -p "$app_bundle/PrivacyInfo.xcprivacy" | grep -oE '"[0-9A-F]{4}\.1"' | sort | tr -d '"\n' || true)"
    [ "$reasons" = 1C8F.135F9.1C617.1CA92.1E174.1 ] \
        || fail "the watchOS app's PrivacyInfo.xcprivacy doesn't have the SDK's four reasons and the app's own (${reasons:-none})."
    [ "$(plutil -extract NSPrivacyTracking raw "$app_bundle/PrivacyInfo.xcprivacy")" = false ] \
        || fail "the watchOS app's PrivacyInfo.xcprivacy lost the app's own NSPrivacyTracking."
    [ "$(plutil -extract ITSAppUsesNonExemptEncryption raw "$app_bundle/Info.plist")" = false ] \
        || fail "the watchOS app's Info.plist has no ITSAppUsesNonExemptEncryption."
    echo "== watchOS app: privacy manifest with the SDK's reasons and the app's, and no export-compliance question"
fi

# 3. Central Package Management: the SDK's references are implicit, and the app's own come from
# Directory.Packages.props. That file also versions the packages the SDK adds, as a solution does when another of its
# projects, such as a Razor library with the pages, references Kebechet.Watchious.Controls.
new_app WatchiousCpm "$TEMPLATE_HIVE" "$VERSION"
cat > "$WORK_ABS/WatchiousCpm/Directory.Packages.props" <<EOF
<Project>
  <PropertyGroup>
    <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
  </PropertyGroup>
  <ItemGroup>
    <PackageVersion Include="Kebechet.Watchious.Messaging" Version="$VERSION" />
    <PackageVersion Include="Kebechet.Watchious.Controls" Version="$VERSION" />
    <PackageVersion Include="Kebechet.Watchious.Preview" Version="$VERSION" />
    <PackageVersion Include="Kebechet.Watchious.Hosts.WearOS" Version="$VERSION" />
    <PackageVersion Include="Kebechet.Watchious.Hosts.watchOS" Version="$VERSION" />
  </ItemGroup>
</Project>
EOF
add_to_project "$WORK_ABS/WatchiousCpm/WatchiousCpm.csproj" '
  <ItemGroup>
    <PackageReference Include="Kebechet.Watchious.Messaging" />
  </ItemGroup>
'
run restore-cpm "$DOTNET" restore "$WORK/WatchiousCpm/WatchiousCpm.csproj" -nologo
check_restore WatchiousCpm "${BASE_PACKAGES[@]}" Messaging
CPM="$WORK/WatchiousCpm/WatchiousCpm.csproj"
run cpm-versions "$DOTNET" msbuild "$CPM" -nologo -t:_WatchiousCheckPackageVersions -p:TargetFramework=$FRAMEWORK
! grep -q 'WATCHIOUS022' "$LOGS/cpm-versions.log" || fail "packages of the SDK's version give WATCHIOUS022 (log: $LOGS/cpm-versions.log)."
packages_props="$WORK_ABS/WatchiousCpm/Directory.Packages.props"
sed -e "s|Messaging\" Version=\"$VERSION\"|Messaging\" Version=\"0.0.1-older\"|" -e "s|Controls\" Version=\"$VERSION\"|Controls\" Version=\"0.0.2-older\"|" \
    "$packages_props" > "$packages_props.new"
mv "$packages_props.new" "$packages_props"
run cpm-versions-older "$DOTNET" msbuild "$CPM" -nologo -t:_WatchiousCheckPackageVersions -p:TargetFramework=$FRAMEWORK
for older in 'Kebechet.Watchious.Messaging has the version 0.0.1-older' 'Kebechet.Watchious.Controls has the version 0.0.2-older'; do
    grep "Directory\.Packages\.props.*warning WATCHIOUS022: Watchious: $older" "$LOGS/cpm-versions-older.log" > /dev/null \
        || fail "no WATCHIOUS022 says that $older (log: $LOGS/cpm-versions-older.log)."
done
# The Import of an iPhone project, and the watch project it embeds, each with a version of the SDK.
mkdir -p "$WORK_ABS/Companion"
cat > "$WORK_ABS/Companion/Phone.proj" <<EOF
<Project>
  <Import Project="../build/Watchious.Sdk.Companion.targets" Sdk="Kebechet.Watchious.Sdk" Version="$VERSION" />
  <ItemGroup>
    <WatchiousWatchApp Include="Same.csproj;Older.csproj" />
  </ItemGroup>
</Project>
EOF
printf '<Project Sdk="Kebechet.Watchious.Sdk/%s">\n</Project>\n' "$VERSION" > "$WORK_ABS/Companion/Same.csproj"
printf '<Project Sdk="Kebechet.Watchious.Sdk/0.0.1-older">\n</Project>\n' > "$WORK_ABS/Companion/Older.csproj"
run companion-versions "$DOTNET" msbuild "$WORK/Companion/Phone.proj" -nologo -t:_WatchiousCheckCompanionVersion
grep -q 'warning WATCHIOUS022.*Older\.csproj names version 0\.0\.1-older' "$LOGS/companion-versions.log" && ! grep -q 'Same\.csproj names' "$LOGS/companion-versions.log" \
    || fail "no WATCHIOUS022 for the one watch project of another version than the Import (log: $LOGS/companion-versions.log)."
echo "== WATCHIOUS022: a warning for a Watchious package, and for a companion Import, at another version than the SDK"
if [ "$IS_MACOS" != true ]; then
    run remote-properties "$DOTNET" msbuild "$APP1" -nologo -t:_WatchiousCheckRemoteProperties -p:TargetFramework=$FRAMEWORK-watchos \
        -p:WatchiousRemoteMac=user@host -p:Configuration=Release -p:ApplicationVersion=7 -p:ApplicationId=com.example.other
    [ "$(grep -o 'WATCHIOUS019.*without the property [A-Za-z]*' "$LOGS/remote-properties.log" | sed 's/.* //' | sort -u)" = ApplicationId ] \
        || fail "WATCHIOUS019 doesn't name ApplicationId alone, which the remote Mac doesn't get (log: $LOGS/remote-properties.log)."
    echo "== WATCHIOUS019: a warning for a property that the remote Mac doesn't get"
fi

# 4. The SDK version: --sdk-version names another one. Installed from its source folder, the template has no version of
# its own, which only its pack stamps: its app names the token, and the restore fails (the README says to pass
# --sdk-version then).
new_app WatchiousSdkVersion "$TEMPLATE_HIVE" 9.9.9-other --sdk-version 9.9.9-other
run install-template-source "$DOTNET" new install "$(native_path "$TEMPLATE_SOURCE")" --debug:custom-hive "$TEMPLATE_SOURCE_HIVE"
new_app WatchiousFromSource "$TEMPLATE_SOURCE_HIVE" WATCHIOUS_SDK_VERSION_VALUE
echo "== dotnet restore WatchiousFromSource, which must fail"
if "$DOTNET" restore "$WORK/WatchiousFromSource/WatchiousFromSource.csproj" -nologo > "$LOGS/restore-from-source.log" 2>&1; then
    fail "an app from the template's source folder, which names no SDK version, restored."
fi
grep -q "MSB4236.*Kebechet\.Watchious\.Sdk/WATCHIOUS_SDK_VERSION_VALUE" "$LOGS/restore-from-source.log" \
    || fail "the restore of an app from the template's source folder didn't fail with MSB4236 for Kebechet.Watchious.Sdk/WATCHIOUS_SDK_VERSION_VALUE (log: $LOGS/restore-from-source.log)."
echo "== an app from the template's source folder names no SDK version, and its restore fails with MSB4236"
new_app WatchiousFromSourceVersion "$TEMPLATE_SOURCE_HIVE" "$VERSION" --sdk-version "$VERSION"
run restore-from-source-version "$DOTNET" restore "$WORK/WatchiousFromSourceVersion/WatchiousFromSourceVersion.csproj" -nologo
check_restore WatchiousFromSourceVersion "${BASE_PACKAGES[@]}"

# 5. Live mode: dotnet build -t:WatchiousLive starts a live host, which comes from the SDK package.
live_apk="$(property "$APP1" WatchiousWearOSLiveApk -p:TargetFramework=$FRAMEWORK-android | tr '\\' '/')"
grep -qi "kebechet.watchious.sdk/$VERSION_LOWER/live/WearOS/watchious-live\.apk\$" <<< "$live_apk" && [ -f "$live_apk" ] \
    || fail "the Wear OS live host isn't the SDK package's: WatchiousWearOSLiveApk is '$live_apk'."
live_sources="$(property "$APP1" WatchiousWatchOSLiveDirectory -p:TargetFramework=$FRAMEWORK | tr '\\' '/')"
grep -qi "kebechet.watchious.sdk/$VERSION_LOWER/live/watchOS/\$" <<< "$live_sources" \
    && [ -f "$live_sources/LiveRuntime.swift" ] && [ -f "$live_sources/LiveWatch.swift" ] && [ -f "$live_sources/Info.plist" ] \
    || fail "the watchOS live host's sources aren't the SDK package's: WatchiousWatchOSLiveDirectory is '$live_sources'."
echo "== the live hosts are the SDK package's: $live_apk, $live_sources"
expect_failure live-preview "WatchiousLive starts the live host on a watch" \
    "$DOTNET" build "$APP1" -t:WatchiousLive -f $FRAMEWORK -p:WatchiousLivePort=5300 -nologo
grep -qF "dotnet run -f $FRAMEWORK -- --live --urls=http://localhost:5300" "$LOGS/live-preview.log" \
    || fail "-t:WatchiousLive -p:WatchiousLivePort=5300 doesn't tell to start the app on port 5300 (log: $LOGS/live-preview.log)."
echo "== it tells to start the app on its port: dotnet run -f $FRAMEWORK -- --live --urls=http://localhost:5300"
expect_failure screenshots-preview "error WATCHIOUS033" \
    "$DOTNET" build "$APP1" -t:WatchiousScreenshots -f $FRAMEWORK -nologo
expect_failure live-watch-url "an Apple Watch can't reach the app at http://localhost:5293" \
    "$DOTNET" msbuild "$APP1" -nologo -t:_WatchiousCheckLiveWatchUrl -p:TargetFramework=$FRAMEWORK-watchos -p:RuntimeIdentifier=ios-arm64
if [ "$WATCHOS" != true ]; then
    no_device=-p:Device=watchious-smoke-no-device
    # .NET 11 takes an unknown device for the name of an emulator that it should start.
    [ "$FRAMEWORK" = net10.0 ] || no_device="-p:AdbTarget=-s watchious-smoke-no-device"
    expect_failure live-wearos "adb can't reach" \
        "$DOTNET" build "$APP1" -t:WatchiousLive -f $FRAMEWORK-android "$no_device" -nologo
    # adb's own words: the target's error alone doesn't prove that it found adb and ran it.
    grep -qF "device 'watchious-smoke-no-device' not found" "$LOGS/live-wearos.log" \
        || fail "adb didn't answer for watchious-smoke-no-device, so the target didn't find adb (log: $LOGS/live-wearos.log)."
    echo "== adb answered: device 'watchious-smoke-no-device' not found"
else
    run live-watchos "$DOTNET" build "$APP2" -t:_WatchiousBuildLiveWatchApp -f $FRAMEWORK-watchos -nologo
    live_app="$(find "$WORK_ABS/WatchiousOptional/obj" -path "*$FRAMEWORK-watchos*" -name WatchiousLive.app -type d 2>/dev/null | head -1)"
    [ -n "$live_app" ] || fail "the watchOS live host wasn't built (no WatchiousLive.app in obj)."
    [ -f "$live_app/smoke_logo@2x.png" ] || fail "the watchOS live host doesn't have the app's images: $(ls "$live_app")"
    [ -f "$live_app/Smoke-Regular.ttf" ] || fail "the watchOS live host doesn't have the app's font: $(ls "$live_app")"
    codesign --verify "$live_app" || fail "the watchOS live host $live_app isn't signed."
    live_bundle_id="$(plutil -extract CFBundleIdentifier raw "$live_app/Info.plist")"
    live_platform="$(plutil -extract CFBundleSupportedPlatforms.0 raw "$live_app/Info.plist")"
    [ "$live_bundle_id" = com.kebechet.watchious.live ] && [ "$live_platform" = WatchSimulator ] \
        || fail "the watchOS live host is $live_bundle_id for $live_platform, not com.kebechet.watchious.live for WatchSimulator."
    echo "== watchOS live host for the simulator: $live_app"

    # An iPhone app with the watch app inside, whose project has another version. The item names no provisioning profile, as only a
    # device needs one.
    phone_id="$(property "$APP2" ApplicationId -p:TargetFramework=$FRAMEWORK-watchos)"
    mkdir -p "$WORK_ABS/WatchiousPhone"
    cat > "$WORK_ABS/WatchiousPhone/WatchiousPhone.csproj" <<EOF
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>$FRAMEWORK-ios</TargetFramework>
    <OutputType>Exe</OutputType>
    <ApplicationId>$phone_id</ApplicationId>
    <ApplicationTitle>Phone</ApplicationTitle>
    <ApplicationDisplayVersion>2.5</ApplicationDisplayVersion>
    <ApplicationVersion>42</ApplicationVersion>
    <SupportedOSPlatformVersion>18.0</SupportedOSPlatformVersion>
  </PropertyGroup>
  <Import Project="../build/Watchious.Sdk.Companion.targets" Sdk="Kebechet.Watchious.Sdk" Version="$VERSION" />
  <ItemGroup>
    <WatchiousWatchApp Include="../WatchiousOptional/WatchiousOptional.csproj" />
  </ItemGroup>
</Project>
EOF
    cat > "$WORK_ABS/WatchiousPhone/Info.plist" <<'EOF'
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
    <key>UIApplicationSceneManifest</key>
    <dict>
        <key>UIApplicationSupportsMultipleScenes</key>
        <false/>
    </dict>
</dict>
</plist>
EOF
    printf 'UIKit.UIApplication.Main(args, null, typeof(AppDelegate));\n\n[Foundation.Register("AppDelegate")]\npublic class AppDelegate : UIKit.UIApplicationDelegate;\n' \
        > "$WORK_ABS/WatchiousPhone/Program.cs"

    # A version in the watch app's own Info.plist wins over the iPhone app's, which only the App Store would notice.
    watch_plist="$WORK_ABS/WatchiousOptional/Platforms/watchOS/Info.plist"
    plutil -insert CFBundleVersion -string 7 "$watch_plist"
    expect_failure build-phone-refused 'WATCHIOUS036: Watchious: the watch app has version 2.5 (7) and the iPhone app 2.5 (42).' \
        "$DOTNET" build "$WORK/WatchiousPhone/WatchiousPhone.csproj" -nologo
    plutil -remove CFBundleVersion "$watch_plist"

    run build-phone "$DOTNET" build "$WORK/WatchiousPhone/WatchiousPhone.csproj" -nologo
    phone_app="$(find "$WORK_ABS/WatchiousPhone/bin" -name WatchiousPhone.app -type d 2>/dev/null | head -1)"
    [ -n "$phone_app" ] || fail "the iPhone app with the watch app inside wasn't built (log: $LOGS/build-phone.log)."
    embedded="$(find "$phone_app/Watch" -maxdepth 1 -name '*.app' -type d 2>/dev/null)"
    [ -d "$embedded" ] && [ "$(plutil -extract WKCompanionAppBundleIdentifier raw "$embedded/Info.plist")" = "$phone_id" ] \
        || fail "the iPhone app $phone_app has no watch app in Watch that names it, $phone_id, as its companion."
    embedded_version="$(plutil -extract CFBundleShortVersionString raw "$embedded/Info.plist") ($(plutil -extract CFBundleVersion raw "$embedded/Info.plist"))"
    [ "$embedded_version" = "2.5 (42)" ] || fail "the watch app in the iPhone app has version $embedded_version, not the iPhone app's 2.5 (42)."
    codesign --verify --strict "$embedded" || fail "the signature of the watch app in the iPhone app is broken."
    echo "== iPhone app with the watch app as its companion: $phone_app"
fi

echo "== package smoke passed: $VERSION (logs in $LOGS)"
