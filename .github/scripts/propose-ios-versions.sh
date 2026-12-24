#!/usr/bin/env bash
# Opens a pull request that adds the .NET for iOS versions which passed the watchOS canary to WatchiousTestedIOSSdkVersions,
# when there are new ones. Used by .github/workflows/watchos-canary.yml:
#
#   .github/scripts/propose-ios-versions.sh [--dry-run] <folder with the canary's logs>
#
#   GH_TOKEN   for gh, with contents: write and pull-requests: write
#
# GitHub refuses the pull request unless the repository allows it (Settings > Actions > General > "Allow GitHub Actions to
# create and approve pull requests"). The branch is pushed then, and the run says where to open the pull request by hand.
# --dry-run only shows the change.
set -euo pipefail

DRY_RUN=false
if [ "${1:-}" = --dry-run ]; then
    DRY_RUN=true
    shift
fi
LOGS="$1"
cd "$(dirname "${BASH_SOURCE[0]}")/../.."
FILE=src/Watchious.Sdk/build/Watchious.Sdk.watchOS.targets
PROPERTY=WatchiousTestedIOSSdkVersions

tested="$(sed -n "s|.*<$PROPERTY [^>]*>\(.*\)</$PROPERTY>.*|\1|p" "$FILE")"
[ -n "$tested" ] || { echo "::error::$FILE has no $PROPERTY." >&2; exit 1; }
new=()
while read -r version; do
    [[ "$version" =~ ^[0-9]+(\.[0-9]+)+$ ]] || continue
    case ";$tested;" in
        *";$version;"*) ;;
        *) new+=("$version") ;;
    esac
done < <(find "$LOGS" -name untested-ios-sdk-version.txt -exec cat {} + | tr -d '\r' | sort -V -u)
if [ ${#new[@]} -eq 0 ]; then
    echo "== No new .NET for iOS version passed the canary (tested: $tested)."
    exit 0
fi

list="$tested$(printf ';%s' "${new[@]}")"
sed -i "s|\(<$PROPERTY [^>]*>\).*\(</$PROPERTY>\)|\1$list\2|" "$FILE"
git --no-pager diff -- "$FILE"
[ "$DRY_RUN" = false ] || exit 0

names="$(printf '%s and ' "${new[@]}")"
names="${names% and }"
branch="canary/ios-$(printf '%s-' "${new[@]}" | sed 's/-$//')"
if git ls-remote --exit-code origin "refs/heads/$branch" > /dev/null; then
    echo "== The branch $branch is there already, from an earlier run."
    exit 0
fi
title="Add .NET for iOS $names to the tested versions"
git switch -c "$branch"
git -c user.name='github-actions[bot]' -c user.email='41898282+github-actions[bot]@users.noreply.github.com' commit -m "$title" -- "$FILE"
git push origin "$branch"

run="$GITHUB_SERVER_URL/$GITHUB_REPOSITORY/actions/runs/$GITHUB_RUN_ID"
body="The watchOS canary built the sample with .NET for iOS $names, started it in the watch simulator and clicked through it: $run

- [ ] Start the app on a real Apple Watch.
- [ ] Name the version in the README (\"Tested .NET for iOS versions\") and move the workload set that the workflows pin.

GitHub waits for \"Approve workflows to run\" before it tests a pull request that a workflow opened."
if ! gh pr create --base main --head "$branch" --title "$title" --body "$body"; then
    echo "::warning::GitHub refused the pull request. Open it by hand: $GITHUB_SERVER_URL/$GITHUB_REPOSITORY/compare/main...$branch?expand=1 (or allow it under Settings > Actions > General > Allow GitHub Actions to create and approve pull requests)"
fi
