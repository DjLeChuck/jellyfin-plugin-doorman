#!/usr/bin/env bash
# Builds the plugin and writes the release archive. Prints the path of the archive.
# Usage: scripts/package.sh [output directory, default: dist]
set -euo pipefail

root=$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)
project=$root/Jellyfin.Plugin.Doorman
out=$(mkdir -p "${1:-$root/dist}" && cd "${1:-$root/dist}" && pwd)

field() { yq -r ".$1" "$project/build.yaml"; }
version=$(field version)

check() {
    if [[ "$2" != "$3" ]]; then
        echo "$1 is '$2', build.yaml says '$3'" >&2
        exit 1
    fi
}
for property in Version AssemblyVersion FileVersion; do
    check "$property in the csproj" \
        "$(sed -n "s:.*<$property>\(.*\)</$property>.*:\1:p" "$project/Jellyfin.Plugin.Doorman.csproj")" "$version"
done
for key in version guid name targetAbi; do
    check "$key in meta.json" "$(jq -r ".$key" "$project/meta.json")" "$(field "$key")"
done
# The guid is also written in the code and in the configuration page: a plugin that disagrees with them cannot be
# configured.
check "The guid in Plugin.cs" "$(sed -n 's/.*Guid\.Parse("\([^"]*\)").*/\1/p' "$project/Plugin.cs")" "$(field guid)"
check "pluginId in configPage.js" "$(sed -n "s/^const pluginId = '\([^']*\)';$/\1/p" "$project/Web/configPage.js")" "$(field guid)"
"$root/scripts/changelog.sh" "$version" > /dev/null

dotnet build "$project" -c Release >&2

# No meta.json in the archive: Jellyfin would keep its "autoUpdate" over the one of a repository install.
# It writes its own from the repository manifest, and downloads the image from there.
stage=$(mktemp -d)
trap 'rm -rf "$stage"' EXIT
cp "$project/bin/Release/net10.0/Jellyfin.Plugin.Doorman.dll" "$root/LICENSE" "$stage/"
archive=$out/doorman_$version.zip
rm -f "$archive"
(cd "$stage" && python3 -m zipfile -c "$archive" Jellyfin.Plugin.Doorman.dll LICENSE)
echo "$archive"
