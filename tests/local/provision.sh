#!/usr/bin/env bash
set -euo pipefail

root=$(git rev-parse --show-toplevel)
JF_URL=${JF_URL:-http://127.0.0.1:8096}
user='test'
pass=test-pass-1
client='MediaBrowser Client="na-provision", Device="cli", DeviceId="na-provision", Version="0.1"'
json='Content-Type: application/json'

if [[ $(curl -s "$JF_URL/System/Info/Public" | jq -r .StartupWizardCompleted) == false ]]; then
    curl -s -X POST -H "$json" -d '{"UICulture":"en-US","MetadataCountryCode":"US","PreferredMetadataLanguage":"en"}' "$JF_URL/Startup/Configuration" >/dev/null
    # The first GET creates the default user that the POST below renames.
    curl -s "$JF_URL/Startup/User" >/dev/null
    curl -s -X POST -H "$json" -d "$(printf '{"Name":"%s","Password":"%s"}' "$user" "$pass")" "$JF_URL/Startup/User" >/dev/null
    curl -s -X POST -H "$json" -d '{"EnableRemoteAccess":true,"EnableAutomaticPortMapping":false}' "$JF_URL/Startup/RemoteAccess" >/dev/null
    curl -s -X POST "$JF_URL/Startup/Complete" >/dev/null
fi

token=$(curl -s -X POST -H "$json" -H "Authorization: $client" \
    -d "$(printf '{"Username":"%s","Pw":"%s"}' "$user" "$pass")" "$JF_URL/Users/AuthenticateByName" | jq -r .AccessToken)
h="Authorization: $client, Token=\"$token\""

add_library() {
    local name=$1 type=$2 path=$3 body
    body=$(printf '{"LibraryOptions":{"PathInfos":[{"Path":"%s"}],"EnableRealtimeMonitor":false,"EnableEmbeddedTitles":false,"MetadataSavers":[],"TypeOptions":[]}}' "$path")
    curl -s -o /dev/null -X POST -H "$h" -H "$json" -d "$body" \
        "$JF_URL/Library/VirtualFolders?name=$name&collectionType=$type&refreshLibrary=false"
}

if [[ $(curl -s -H "$h" "$JF_URL/Library/VirtualFolders" | jq length) -eq 0 ]]; then
    add_library Movies movies "$root/.dev/media/movies"
    add_library Shows tvshows "$root/.dev/media/shows"
fi
# Checked on its own: an instance provisioned before this library existed gets it too.
if ! curl -s -H "$h" "$JF_URL/Library/VirtualFolders" | jq -e 'any(.[]; .Name == "Private")' >/dev/null; then
    add_library Private homevideos "$root/.dev/media/private"
fi

curl -s -o /dev/null -X POST -H "$h" "$JF_URL/Library/Refresh"
# Wait for the scan: 5 movie files, 3 episodes and 2 home videos are expected.
for _ in $(seq 60); do
    n=$(curl -s -H "$h" "$JF_URL/Items?Recursive=true&IncludeItemTypes=Movie,Episode,Video&Limit=0" | jq .TotalRecordCount)
    if [[ "$n" =~ ^[0-9]+$ ]] && ((n >= 10)); then
        break
    fi
    sleep 2
done

find_id() {
    curl -s -H "$h" --get --data-urlencode "searchTerm=$1" "$JF_URL/Items?Recursive=true&IncludeItemTypes=Movie" |
        jq -r '.Items[0].Id'
}

uhd_source() {
    curl -s -H "$h" "$JF_URL/Items/$1" |
        jq -r '[.MediaSources[] | select(.MediaStreams[]? | select(.Type == "Video" and .Width >= 3800))][0].Id'
}

mixed=$(find_id Chimera)
private=$(curl -s -H "$h" "$JF_URL/Library/VirtualFolders" | jq -r '.[] | select(.Name == "Private") | .ItemId')
hidden=$(curl -s -H "$h" "$JF_URL/Items?Recursive=true&ParentId=$private&IncludeItemTypes=Video" | jq -r '.Items[] | select(.Name == "Marmalade") | .Id')

# Add the library rule next to the default one.
plugin=$JF_URL/Plugins/3f6c1d2a-8b4e-4c7a-9e51-6d2b7a9c4e10/Configuration
curl -s -H "$h" "$plugin" |
    jq --arg lib "$private" '.Rules |= (map(select(.Name != "Private stays home")) + [{Name: "Private stays home", Enabled: true,
        Zones: ["Remote"], UserMode: "AllExcept", Users: [], Libraries: [$lib], MinWidth: 0, MinHeight: 0}])' |
    curl -sf -o /dev/null -X POST -H "$h" -H "$json" -d @- "$plugin"

echo "export JF_URL=$JF_URL"
echo "export JF_USER=$user"
echo "export JF_PASS=$pass"
echo "export UHD_ONLY=$(find_id Sapphire)"
echo "export MIXED=$mixed"
echo "export MIXED_4K=$(uhd_source "$mixed")"
echo "export SEARCH=Sapphire"
echo "export HIDDEN_LIB=$private"
echo "export HIDDEN_ITEM=$hidden"
echo "export HIDDEN_SEARCH=Marmalade"
echo "export HIDDEN_GENRE=Secretgenre"
