#!/usr/bin/env bash
# Adds the version described by build.yaml to the plugin repository manifest, replacing it if it is there.
# Usage: scripts/update-manifest.sh <manifest.json> <archive> <archive URL> <image URL>
set -euo pipefail

if [[ $# -ne 4 ]]; then
    echo "usage: $0 <manifest.json> <archive> <archive URL> <image URL>" >&2
    exit 2
fi
manifest=$1 archive=$2 source_url=$3 image_url=$4
root=$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)

# MD5 is what Jellyfin checks the download against.
checksum=$(md5sum "$archive" | cut -d' ' -f1)

changelog=$("$root/scripts/changelog.sh" "$(yq -r .version "$root/Jellyfin.Plugin.Doorman/build.yaml")")

previous='[]'
if [[ -s "$manifest" ]]; then
    previous=$(cat "$manifest")
fi

yq -o=json "$root/Jellyfin.Plugin.Doorman/build.yaml" | jq \
    --argjson previous "$previous" \
    --arg changelog "$changelog" \
    --arg checksum "$checksum" \
    --arg sourceUrl "$source_url" \
    --arg imageUrl "$image_url" \
    --arg timestamp "$(date -u +%Y-%m-%dT%H:%M:%SZ)" '
    . as $build
    | [{
        guid, name, overview,
        description: (.description | rtrimstr("\n")),
        owner, category,
        imageUrl: $imageUrl,
        versions: ([{
            version: $build.version,
            changelog: $changelog,
            targetAbi: $build.targetAbi,
            sourceUrl: $sourceUrl,
            checksum: $checksum,
            timestamp: $timestamp
        }] + [$previous[] | select(.guid == $build.guid) | .versions[] | select(.version != $build.version)])
    }]' > "$manifest.tmp"
mv "$manifest.tmp" "$manifest"
