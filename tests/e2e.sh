#!/usr/bin/env bash
set -euo pipefail

for v in JF_URL JF_USER JF_PASS UHD_ONLY MIXED MIXED_4K SEARCH; do
    if [[ -z "${!v:-}" ]]; then
        echo "Missing variable: $v" >&2
        exit 1
    fi
done

client='MediaBrowser Client="na-e2e", Device="cli", DeviceId="na-e2e", Version="0.1"'
auth=$(curl -s -X POST "$JF_URL/Users/AuthenticateByName" \
    -H "Authorization: $client" -H 'Content-Type: application/json' \
    -d "$(printf '{"Username":"%s","Pw":"%s"}' "$JF_USER" "$JF_PASS")")
token=$(jq -r .AccessToken <<<"$auth")
uid=$(jq -r .User.Id <<<"$auth")
if [[ "$token" == null ]]; then
    echo "Authentication failed" >&2
    exit 1
fi

h="Authorization: $client, Token=\"$token\""

get() { curl -s -H "$h" "$JF_URL$1"; }

# A one-byte range keeps the check cheap on stream and download endpoints.
code() { curl -s -o /dev/null -w '%{http_code}' -H "$h" -r 0-0 "$JF_URL$1"; }

row() { printf '%-36s: %s\n' "$1" "$2"; }

echo "== Catalog"
row "Movies + series (TotalRecordCount)" "$(get "/Items?userId=$uid&Recursive=true&IncludeItemTypes=Movie,Series&Limit=0" | jq .TotalRecordCount)"
row "4K-only movie in /Items" "$(get "/Items?userId=$uid&Recursive=true&IncludeItemTypes=Movie&Fields=MediaSources" | jq --arg id "$UHD_ONLY" '[.Items[] | select(.Id == $id)] | length')"
row "4K-only movie in Latest" "$(get "/Items/Latest?userId=$uid&Limit=200" | jq --arg id "$UHD_ONLY" '[.[] | select(.Id == $id)] | length')"
row "Search \"$SEARCH\"" "$(get "/Search/Hints?userId=$uid&searchTerm=$SEARCH" | jq --arg id "$UHD_ONLY" '[.SearchHints[] | select(.Id == $id)] | length')"
row "NextUp (count)" "$(get "/Shows/NextUp?userId=$uid&Limit=200" | jq .TotalRecordCount)"

echo "== Direct access"
row "GET /Items/{4K-only}" "$(code "/Items/$UHD_ONLY?userId=$uid")"
if [[ -n "${COLLECTION:-}" ]]; then
    row "GET /Items/{4K collection}" "$(code "/Items/$COLLECTION?userId=$uid")"
    row "4K collection in BoxSets" "$(get "/Items?userId=$uid&Recursive=true&IncludeItemTypes=BoxSet" | jq --arg id "$COLLECTION" '[.Items[] | select(.Id == $id)] | length')"
fi
row "Mixed movie sources (item)" "$(get "/Items/$MIXED?userId=$uid" | jq '.MediaSources | length')"
row "Mixed movie sources (PlaybackInfo)" "$(curl -s -X POST -H "$h" -H 'Content-Type: application/json' -d '{}' "$JF_URL/Items/$MIXED/PlaybackInfo?userId=$uid" | jq '.MediaSources | length')"

echo "== Playback"
row "Mixed stream, 4K source" "$(code "/Videos/$MIXED/stream?static=true&mediaSourceId=$MIXED_4K")"
row "Mixed stream, no source" "$(code "/Videos/$MIXED/stream?static=true")"
row "Download 4K version" "$(code "/Items/$MIXED_4K/Download")"
row "Download 4K-only movie" "$(code "/Items/$UHD_ONLY/Download")"
