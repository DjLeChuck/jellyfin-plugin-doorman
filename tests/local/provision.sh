#!/usr/bin/env bash
set -euo pipefail

root=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
JF_URL=${JF_URL:-http://127.0.0.1:8096}
user='test'
# The server also listens on the LAN, to be reached as a remote client: its administrator gets a random password.
passfile=$root/.dev/password
pass=${JF_PASS:-}
if [[ -z "$pass" && -f "$passfile" ]]; then
    pass=$(<"$passfile")
fi
client='MediaBrowser Client="dm-provision", Device="cli", DeviceId="dm-provision", Version="0.1"'
json='Content-Type: application/json'

if [[ $(curl -sSf "$JF_URL/System/Info/Public" | jq -r .StartupWizardCompleted) == false ]]; then
    [[ -n "$pass" ]] || pass=$(head -c 18 /dev/urandom | base64 | tr '+/' '-_')
    (umask 077 && printf '%s\n' "$pass" >"$passfile")
    curl -sSf -X POST -H "$json" -d '{"UICulture":"en-US","MetadataCountryCode":"US","PreferredMetadataLanguage":"en"}' "$JF_URL/Startup/Configuration" >/dev/null
    # The first GET creates the default user that the POST below renames.
    curl -sSf "$JF_URL/Startup/User" >/dev/null
    curl -sSf -X POST -H "$json" -d "$(printf '{"Name":"%s","Password":"%s"}' "$user" "$pass")" "$JF_URL/Startup/User" >/dev/null
    curl -sSf -X POST -H "$json" -d '{"EnableRemoteAccess":true,"EnableAutomaticPortMapping":false}' "$JF_URL/Startup/RemoteAccess" >/dev/null
    curl -sSf -X POST "$JF_URL/Startup/Complete" >/dev/null
fi

if [[ -z "$pass" ]]; then
    echo "Set JF_PASS to the password of '$user', or delete .dev/server to start over" >&2
    exit 1
fi

token=$(curl -sSf -X POST -H "$json" -H "Authorization: $client" \
    -d "$(printf '{"Username":"%s","Pw":"%s"}' "$user" "$pass")" "$JF_URL/Users/AuthenticateByName" | jq -r .AccessToken)
h="Authorization: $client, Token=\"$token\""

add_library() {
    local name=$1 type=$2 path=$3 body
    body=$(printf '{"LibraryOptions":{"PathInfos":[{"Path":"%s"}],"EnableRealtimeMonitor":false,"EnableEmbeddedTitles":false,"MetadataSavers":[],"TypeOptions":[]}}' "$path")
    curl -sSf -o /dev/null -X POST -H "$h" -H "$json" -d "$body" \
        "$JF_URL/Library/VirtualFolders?name=$name&collectionType=$type&refreshLibrary=false"
}

if [[ $(curl -sSf -H "$h" "$JF_URL/Library/VirtualFolders" | jq length) -eq 0 ]]; then
    add_library Movies movies "$root/.dev/media/movies"
    add_library Shows tvshows "$root/.dev/media/shows"
fi
# Checked on its own: an instance provisioned before this library existed gets it too.
if ! curl -sSf -H "$h" "$JF_URL/Library/VirtualFolders" | jq -e 'any(.[]; .Name == "Private")' >/dev/null; then
    add_library Private homevideos "$root/.dev/media/private"
fi

curl -sSf -o /dev/null -X POST -H "$h" "$JF_URL/Library/Refresh"
# Wait for the scan to be over.
for _ in $(seq 60); do
    sleep 2
    state=$(curl -sSf -H "$h" "$JF_URL/ScheduledTasks" | jq -r '.[] | select(.Key == "RefreshLibrary") | .State')
    [[ "$state" != Idle ]] || break
done
if [[ "$state" != Idle ]]; then
    echo "The library scan is still running: run this script again once it is over" >&2
    exit 1
fi

find_id() {
    curl -sSf -H "$h" --get --data-urlencode "searchTerm=$1" "$JF_URL/Items?Recursive=true&IncludeItemTypes=Movie" |
        jq -r '.Items[0].Id'
}

uhd_source() {
    curl -sSf -H "$h" "$JF_URL/Items/$1" |
        jq -r '[.MediaSources[] | select(.MediaStreams[]? | select(.Type == "Video" and .Width >= 3800))][0].Id'
}

# By folder: the metadata provider may rename a title.
find_path() {
    curl -sSf -H "$h" "$JF_URL/Items?Recursive=true&IncludeItemTypes=Movie&Fields=Path" |
        jq -r --arg dir "/movies/$1/" '[.Items[] | select(.Path | contains($dir))][0].Id'
}

dv_mixed=$(find_path "Lantern (2023)")
dv_source=$(curl -sSf -H "$h" "$JF_URL/Items/$dv_mixed" |
    jq -r '[.MediaSources[] | select(.MediaStreams[]? | select(.Type == "Video" and (.VideoRangeType | startswith("DOVI"))))][0].Id')

mixed=$(find_id Chimera)
private=$(curl -sSf -H "$h" "$JF_URL/Library/VirtualFolders" | jq -r '.[] | select(.Name == "Private") | .ItemId')
hidden=$(curl -sSf -H "$h" "$JF_URL/Items?Recursive=true&ParentId=$private&IncludeItemTypes=Video" | jq -r '.Items[] | select(.Name == "Marmalade") | .Id')

juniper=$(find_path "Juniper (2015)")
trailer=$(curl -sSf -H "$h" "$JF_URL/Items/$juniper/LocalTrailers?userId=$(curl -sSf -H "$h" "$JF_URL/Users/Me" | jq -r .Id)" | jq -r '.[0].Id')
nettle=$(curl -sSf -H "$h" "$JF_URL/Items?Recursive=true&IncludeItemTypes=Series" | jq -r '.Items[] | select(.Name == "Nettle Show") | .Id')
episode=$(curl -sSf -H "$h" "$JF_URL/Items?Recursive=true&ParentId=$nettle&IncludeItemTypes=Episode" | jq -r '.Items[0].Id')

# What a viewer left behind after watching in 4K at home: the first episode played, the third one started.
tamarind=$(curl -sSf -H "$h" "$JF_URL/Items?Recursive=true&IncludeItemTypes=Series" | jq -r '.Items[] | select(.Name == "Tamarind Show") | .Id')
uid=$(curl -sSf -H "$h" "$JF_URL/Users/Me" | jq -r .Id)

# Id of the 4K version of an episode of that show.
tamarind_4k() {
    local id
    id=$(curl -sSf -H "$h" "$JF_URL/Items?userId=$uid&Recursive=true&ParentId=$tamarind&IncludeItemTypes=Episode" |
        jq -r --argjson n "$1" '.Items[] | select(.IndexNumber == $n) | .Id')
    uhd_source "$id"
}

watched=$(tamarind_4k 1)
next_4k=$(tamarind_4k 2)
started=$(tamarind_4k 3)
curl -sSf -o /dev/null -X POST -H "$h" "$JF_URL/UserPlayedItems/$watched?userId=$uid"
curl -sSf -o /dev/null -X POST -H "$h" -H "$json" -d '{"PlaybackPositionTicks":10000000}' "$JF_URL/UserItems/$started/UserData?userId=$uid"

# A collection mixing a 4K-only movie with an allowed one. Items are added separately: given at creation, they
# may not be linked.
collection=$(curl -sSf -H "$h" "$JF_URL/Items?Recursive=true&IncludeItemTypes=BoxSet" |
    jq -r '[.Items[] | select(.Name == "Mixed bag")][0].Id // empty')
[[ -n "$collection" ]] || collection=$(curl -sSf -X POST -H "$h" "$JF_URL/Collections?name=Mixed%20bag" | jq -r .Id)
curl -sSf -o /dev/null -X POST -H "$h" "$JF_URL/Collections/$collection/Items?ids=$(find_id Sapphire),$(find_path "Daylight (2019)")"

# A playlist mixing the same two kinds of movie.
playlist=$(curl -sSf -H "$h" "$JF_URL/Items?userId=$uid&Recursive=true&IncludeItemTypes=Playlist" |
    jq -r '[.Items[] | select(.Name == "Mixed list")][0].Id // empty')
[[ -n "$playlist" ]] || playlist=$(curl -sSf -X POST -H "$h" -H "$json" \
    -d "$(jq -cn --arg a "$(find_id Sapphire)" --arg b "$(find_path "Daylight (2019)")" --arg u "$uid" \
        '{Name: "Mixed list", Ids: [$a, $b], UserId: $u, MediaType: "Video"}')" "$JF_URL/Playlists" | jq -r .Id)

# Add the library, range and tag rules next to the default one.
plugin=$JF_URL/Plugins/3f6c1d2a-8b4e-4c7a-9e51-6d2b7a9c4e10/Configuration
curl -sSf -H "$h" "$plugin" |
    jq --arg lib "$private" 'def rule(name): {Name: name, Enabled: true, Zones: ["Remote"], UserMode: "AllExcept",
            Users: [], Libraries: [], Tags: [], MinWidth: 0, MinHeight: 0, VideoRanges: []};
        .Rules |= (map(select(.Name != "Private stays home" and .Name != "No Dolby Vision away from home" and .Name != "Tagged stays home")) + [
            rule("Tagged stays home") + {Tags: ["secret tag"]},
            rule("Private stays home") + {Libraries: [$lib]},
            rule("No Dolby Vision away from home") + {VideoRanges: ["DolbyVision", "DolbyVisionWithFallback"]}])' |
    curl -sSf -o /dev/null -X POST -H "$h" -H "$json" -d @- "$plugin"

echo "export JF_URL=$JF_URL"
echo "export JF_USER=$user"
echo "export JF_PASS=$pass"
echo "export UHD_ONLY=$(find_id Sapphire)"
echo "export MIXED=$mixed"
echo "export MIXED_4K=$(uhd_source "$mixed")"
echo "export SEARCH=Sapphire"
echo "export MIXED_COLLECTION=$collection"
echo "export PLAYLIST=$playlist"
echo "export DV_ONLY=$(find_path "Ember (2022)")"
echo "export DV_MIXED=$dv_mixed"
echo "export DV_SOURCE=$dv_source"
echo "export HDR_KEPT=\"$(find_path "Meadow (2017)") $(find_path "Harbor (2016)")\""
echo "export HIDDEN_LIB=$private"
echo "export HIDDEN_ITEM=$hidden"
echo "export HIDDEN_SEARCH=Marmalade"
echo "export HIDDEN_GENRE=Secretgenre"
echo "export TAGGED_MOVIE=$juniper"
echo "export TAGGED_EXTRA=$trailer"
echo "export TAGGED_SERIES=$nettle"
echo "export TAGGED_EPISODE=$episode"
echo "export TAG=Secret-Tag"
echo "export VERSIONED_SERIES=$tamarind"
echo "export NEXT_UP_4K=$next_4k"
echo "export RESUME_4K=$started"
