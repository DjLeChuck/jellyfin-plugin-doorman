#!/usr/bin/env bash
set -euo pipefail

# JF_EXPECT says where this client is seen from, "lan" or "remote": every restriction row is checked against it.
# Authenticate with JF_TOKEN (an existing user token, for SSO accounts) or with JF_USER + JF_PASS.
required=(JF_URL JF_EXPECT UHD_ONLY MIXED MIXED_4K SEARCH)
[[ -n "${JF_TOKEN:-}" ]] || required+=(JF_USER JF_PASS)
for v in "${required[@]}"; do
    if [[ -z "${!v:-}" ]]; then
        echo "Missing variable: $v" >&2
        exit 1
    fi
done

if [[ "$JF_EXPECT" != lan && "$JF_EXPECT" != remote ]]; then
    echo "JF_EXPECT must be lan or remote" >&2
    exit 1
fi

client='MediaBrowser Client="dm-e2e", Device="cli", DeviceId="dm-e2e", Version="0.1"'
token=${JF_TOKEN:-}
if [[ -z "$token" ]]; then
    token=$(curl -s -X POST "$JF_URL/Users/AuthenticateByName" \
        -H "Authorization: $client" -H 'Content-Type: application/json' \
        -d "$(jq -cn --arg u "$JF_USER" --arg p "$JF_PASS" '{Username: $u, Pw: $p}')" | jq -r .AccessToken) || token=
fi

h="Authorization: $client, Token=\"$token\""

# Also rejects API keys: they carry no user, so the catalogue would not be filtered.
uid=$(curl -sf -H "$h" "$JF_URL/Users/Me" | jq -r .Id) || uid=
if [[ -z "$uid" || "$uid" == null ]]; then
    echo "Authentication failed" >&2
    exit 1
fi

get() { curl -s -H "$h" "$JF_URL$1"; }

# A one-byte range keeps the check cheap on stream and download endpoints.
code() { curl -s -o /dev/null -w '%{http_code}' -H "$h" -r 0-0 "$JF_URL$1"; }

# Status and full size of the file behind a stream URL, from Content-Range (or Content-Length).
served() {
    curl -s -D - -o /dev/null -H "$h" -r 0-0 "$JF_URL$1" | tr -d '\r' | awk '
        /^HTTP\// { status = $2 }
        tolower($1) == "content-range:" { split($NF, r, "/"); total = r[2] }
        tolower($1) == "content-length:" { length_ = $2 }
        END { print status, (total != "" ? total : (status == 200 ? length_ : "-")) }'
}

row() { printf '%-36s: %s\n' "$1" "$2"; }

# expect LABEL ACTUAL ON_LAN WHEN_REMOTE
failures=0
expect() {
    local wanted=$3
    [[ "$JF_EXPECT" == lan ]] || wanted=$4
    if [[ "$2" == "$wanted" ]]; then
        row "$1" "$2"
    else
        failures=$((failures + 1))
        row "$1" "$2  <-- expected $wanted"
    fi
}

echo "== Catalog"
row "Movies + series (TotalRecordCount)" "$(get "/Items?userId=$uid&Recursive=true&IncludeItemTypes=Movie,Series&Limit=0" | jq .TotalRecordCount)"
expect "4K-only movie in /Items" "$(get "/Items?userId=$uid&Recursive=true&IncludeItemTypes=Movie&Fields=MediaSources" | jq --arg id "$UHD_ONLY" '[.Items[] | select(.Id == $id)] | length')" 1 0
expect "4K-only movie in Latest" "$(get "/Items/Latest?userId=$uid&Limit=200" | jq --arg id "$UHD_ONLY" '[.[] | select(.Id == $id)] | length')" 1 0
expect "Search \"$SEARCH\"" "$(get "/Search/Hints?userId=$uid&searchTerm=$SEARCH" | jq --arg id "$UHD_ONLY" '[.SearchHints[] | select(.Id == $id)] | length')" 1 0
row "NextUp (count)" "$(get "/Shows/NextUp?userId=$uid&Limit=200" | jq .TotalRecordCount)"

# The home screen rows, queried per library as the web client does. Whatever the zone, a listed item
# must be one this client can open.
echo "== Home rows"
broken=0
home_row() {
    local ids id name status bad=0 total=0
    ids=$(get "$2" | jq -r '(if type == "array" then . else .Items end)[] | [.Id, ((.SeriesName // "") + " " + .Name)] | @tsv')
    while IFS=$'\t' read -r id name; do
        [[ -n "$id" ]] || continue
        total=$((total + 1))
        status=$(code "/Items/$id?userId=$uid")
        if [[ "$status" != 20? ]]; then
            bad=$((bad + 1))
            echo "  listed but $status: $name ($id)"
        fi
    done <<<"$ids"
    broken=$((broken + bad))
    row "$1" "$total listed, $bad inaccessible"
}

home_row "Next up" "/Shows/NextUp?userId=$uid&Limit=50"
home_row "Continue watching" "/UserItems/Resume?userId=$uid&Limit=50&MediaTypes=Video"
while IFS=$'\t' read -r view name; do
    home_row "Latest in $name" "/Items/Latest?userId=$uid&ParentId=$view&Limit=50"
done < <(get "/UserViews?userId=$uid" | jq -r '.Items[] | select(.CollectionType != "boxsets" and .CollectionType != "playlists") | [.Id, .Name] | @tsv')

echo "== Direct access"
expect "GET /Items/{4K-only}" "$(code "/Items/$UHD_ONLY?userId=$uid")" 200 404
if [[ -n "${COLLECTION:-}" ]]; then
    expect "GET /Items/{4K collection}" "$(code "/Items/$COLLECTION?userId=$uid")" 200 404
    expect "4K collection in BoxSets" "$(get "/Items?userId=$uid&Recursive=true&IncludeItemTypes=BoxSet" | jq --arg id "$COLLECTION" '[.Items[] | select(.Id == $id)] | length')" 1 0
fi
sources=$(get "/Items/$MIXED?userId=$uid" | jq -c '.MediaSources // []')
expect "Mixed movie sources (item)" "$(jq length <<<"$sources")" 2 1
expect "Mixed movie sources (PlaybackInfo)" "$(curl -s -X POST -H "$h" -H 'Content-Type: application/json' -d '{}' "$JF_URL/Items/$MIXED/PlaybackInfo?userId=$uid" | jq '.MediaSources | length')" 2 1

echo "== Playback"
# Whatever the zone, a served file must be one of the sources this client is offered. A status code
# alone would not tell a 1080p file from the 4K one.
leaks=0
stream() {
    local status size name
    read -r status size < <(served "$2")
    if [[ "$status" != 20? ]]; then
        expect "$1" "$status" "$3" "$4"
        return
    fi
    name=$(jq -r --arg size "$size" 'map(select((.Size | tostring) == $size))[0].Name // empty' <<<"$sources")
    if [[ -z "$name" ]]; then
        leaks=$((leaks + 1))
        name="LEAK? not an offered source"
    fi
    row "$1" "$status, $size bytes ($name)"
    [[ "$JF_EXPECT" == lan && "$status" == "$3" ]] || [[ "$JF_EXPECT" == remote && "$status" == "$4" ]] ||
        failures=$((failures + 1))
}

stream "Mixed stream, 4K source" "/Videos/$MIXED/stream?static=true&mediaSourceId=$MIXED_4K" 206 404
stream "Mixed stream, no source" "/Videos/$MIXED/stream?static=true" 206 206
# Jellyfin serves streams without a token: dropping it must not give more.
expect "Anonymous stream, 4K source" "$(curl -s -o /dev/null -w '%{http_code}' -r 0-0 "$JF_URL/Videos/$MIXED/stream?static=true&mediaSourceId=$MIXED_4K")" 206 404
expect "Download 4K version" "$(code "/Items/$MIXED_4K/Download")" 206 404
expect "Download 4K-only movie" "$(code "/Items/$UHD_ONLY/Download")" 206 404

# Routing also accepts a trailing slash: it must not give more than the plain path.
bypasses=0
for endpoint in Download File; do
    plain=$(code "/Items/$MIXED_4K/$endpoint")
    slashed=$(code "/Items/$MIXED_4K/$endpoint/")
    [[ "$plain" == "$slashed" ]] || bypasses=$((bypasses + 1))
    expect "$endpoint 4K version, trailing slash" "$slashed" 206 404
done

# MIXED_COLLECTION holds a 4K-only movie and an allowed one: browsing it must show what a recursive query shows.
if [[ -n "${MIXED_COLLECTION:-}" ]]; then
    echo "== Browsing"
    ids() { get "/Items?userId=$uid&parentId=$MIXED_COLLECTION$1" | jq -c '[.Items[].Id] | sort'; }
    recursive=$(ids "&recursive=true")
    browsed=$(ids "")
    [[ "$browsed" == "$recursive" ]] || bypasses=$((bypasses + 1))
    expect "Items in the mixed collection" "$(jq length <<<"$browsed")" 2 1
fi

# PLAYLIST holds the 4K-only movie and an allowed one.
if [[ -n "${PLAYLIST:-}" ]]; then
    echo "== Playlist"
    content=$(get "/Playlists/$PLAYLIST/Items?userId=$uid")
    expect "Items in the playlist" "$(jq '.Items | length' <<<"$content")" 2 1
    expect "Playlist TotalRecordCount" "$(jq .TotalRecordCount <<<"$content")" 2 1
    expect "4K-only movie in the playlist" "$(jq --arg id "$UHD_ONLY" '[.Items[] | select(.Id == $id)] | length' <<<"$content")" 1 0
    expect "4K-only id in the playlist itself" "$(get "/Playlists/$PLAYLIST" | jq --arg id "$UHD_ONLY" '[.ItemIds[] | select(. == $id)] | length')" 1 0
fi

# A rule on video ranges: DV_ONLY only exists in a blocked range, DV_MIXED has one other version, DV_SOURCE is its
# blocked one. HDR_KEPT lists movies in ranges no rule blocks.
if [[ -n "${DV_ONLY:-}" ]]; then
    echo "== Video ranges"
    expect "Blocked-range movie in /Items" "$(get "/Items?userId=$uid&Recursive=true&IncludeItemTypes=Movie" | jq --arg id "$DV_ONLY" '[.Items[] | select(.Id == $id)] | length')" 1 0
    expect "GET /Items/{blocked-range movie}" "$(code "/Items/$DV_ONLY?userId=$uid")" 200 404
    expect "Stream blocked-range movie" "$(code "/Videos/$DV_ONLY/stream?static=true")" 206 404
    expect "Anonymous stream" "$(curl -s -o /dev/null -w '%{http_code}' -r 0-0 "$JF_URL/Videos/$DV_ONLY/stream?static=true")" 206 404
    expect "Download blocked-range movie" "$(code "/Items/$DV_ONLY/Download")" 206 404
    sources=$(get "/Items/$DV_MIXED?userId=$uid" | jq -c '.MediaSources // []')
    expect "Mixed movie sources (item)" "$(jq length <<<"$sources")" 2 1
    expect "Mixed movie sources (PlaybackInfo)" "$(curl -s -X POST -H "$h" -H 'Content-Type: application/json' -d '{}' "$JF_URL/Items/$DV_MIXED/PlaybackInfo?userId=$uid" | jq '.MediaSources | length')" 2 1
    stream "Mixed stream, blocked source" "/Videos/$DV_MIXED/stream?static=true&mediaSourceId=$DV_SOURCE" 206 404
    stream "Mixed stream, no source" "/Videos/$DV_MIXED/stream?static=true" 206 206
    expect "Anonymous stream, blocked source" "$(curl -s -o /dev/null -w '%{http_code}' -r 0-0 "$JF_URL/Videos/$DV_MIXED/stream?static=true&mediaSourceId=$DV_SOURCE")" 206 404
    expect "Download blocked version" "$(code "/Items/$DV_SOURCE/Download")" 206 404
    for id in ${HDR_KEPT:-}; do
        expect "GET /Items/{other range}" "$(code "/Items/$id?userId=$uid")" 200 200
    done
fi

# A library hidden by a rule: all of these are non-zero or 20x on the LAN, and zero or 404 where it is hidden.
if [[ -n "${HIDDEN_LIB:-}" ]]; then
    echo "== Hidden library"
    count() { get "$1" | jq --arg v "$2" "[$3 | select(. == \$v)] | length"; }
    expect "Library in My Media" "$(count "/UserViews?userId=$uid" "$HIDDEN_LIB" '.Items[].Id')" 1 0
    expect "Video in /Items" "$(count "/Items?userId=$uid&Recursive=true&IncludeItemTypes=Video" "$HIDDEN_ITEM" '.Items[].Id')" 1 0
    expect "Video in Latest" "$(count "/Items/Latest?userId=$uid&Limit=200" "$HIDDEN_ITEM" '.[].Id')" 1 0
    expect "Search \"$HIDDEN_SEARCH\"" "$(count "/Search/Hints?userId=$uid&searchTerm=$HIDDEN_SEARCH" "$HIDDEN_ITEM" '.SearchHints[].Id')" 1 0
    expect "Genre \"$HIDDEN_GENRE\"" "$(count "/Genres?userId=$uid" "$HIDDEN_GENRE" '.Items[].Name')" 1 0
    expect "GET /Items/{library}" "$(code "/Items/$HIDDEN_LIB?userId=$uid")" 200 404
    expect "GET /Items?parentId={library}" "$(code "/Items?userId=$uid&parentId=$HIDDEN_LIB")" 200 404
    # Binding takes the first value of a repeated parameter: it must not give more than a single one.
    plain=$(code "/Genres?userId=$uid&parentId=$HIDDEN_LIB")
    repeated=$(code "/Genres?userId=$uid&parentId=$HIDDEN_LIB&parentId=x")
    [[ "$plain" == "$repeated" ]] || bypasses=$((bypasses + 1))
    expect "Genres of the library, repeated id" "$repeated" 200 404
    expect "GET /Items/{video}" "$(code "/Items/$HIDDEN_ITEM?userId=$uid")" 200 404
    expect "Stream video" "$(code "/Videos/$HIDDEN_ITEM/stream?static=true")" 206 404
    expect "Anonymous stream" "$(curl -s -o /dev/null -w '%{http_code}' -r 0-0 "$JF_URL/Videos/$HIDDEN_ITEM/stream?static=true")" 206 404
    expect "Download video" "$(code "/Items/$HIDDEN_ITEM/Download")" 206 404
    expect "Anonymous library image" "$(curl -s -o /dev/null -w '%{http_code}' "$JF_URL/Items/$HIDDEN_LIB/Images/Primary")" 200 404
fi

# A series with 1080p and 4K versions, watched in 4K: NEXT_UP_4K is the 4K version of the next episode, listed as
# such on the LAN only. RESUME_4K is a 4K version with a playback position: it stays listed, to keep the position.
if [[ -n "${VERSIONED_SERIES:-}" ]]; then
    echo "== Watched in 4K"
    next=$(get "/Shows/NextUp?userId=$uid&seriesId=$VERSIONED_SERIES" | jq -r '.Items[0].Id // "none"')
    expect "Next episode listed" "$([[ "$next" != none ]] && echo 1 || echo 0)" 1 1
    expect "Next episode is the 4K version" "$([[ "$next" == "$NEXT_UP_4K" ]] && echo 1 || echo 0)" 1 0
    expect "GET /Items/{next episode}" "$(code "/Items/$next?userId=$uid")" 200 200
    # What the web client sends when playing that card: the card id as the wanted source.
    expect "Sources offered to play that card" "$(curl -s -X POST -H "$h" -H 'Content-Type: application/json' -d "{\"MediaSourceId\":\"$RESUME_4K\"}" "$JF_URL/Items/$RESUME_4K/PlaybackInfo?userId=$uid" | jq '.MediaSources | length')" 1 1
    expect "4K version in Continue watching" "$(get "/UserItems/Resume?userId=$uid&MediaTypes=Video" | jq --arg id "$RESUME_4K" '[.Items[] | select(.Id == $id)] | length')" 1 1
fi

# A tag hidden by a rule: a movie with versions, its extra, a series and one of its episodes. All of these are
# non-zero or 20x on the LAN, and zero or 404 where the tag is hidden.
if [[ -n "${TAGGED_MOVIE:-}" ]]; then
    echo "== Hidden tag"
    listed() { get "$1" | jq --arg v "$2" "[$3 | select(. == \$v)] | length"; }
    expect "Movie in /Items" "$(listed "/Items?userId=$uid&Recursive=true&IncludeItemTypes=Movie" "$TAGGED_MOVIE" '.Items[].Id')" 1 0
    expect "Series in /Items" "$(listed "/Items?userId=$uid&Recursive=true&IncludeItemTypes=Series" "$TAGGED_SERIES" '.Items[].Id')" 1 0
    expect "Episode in /Items" "$(listed "/Items?userId=$uid&Recursive=true&IncludeItemTypes=Episode" "$TAGGED_EPISODE" '.Items[].Id')" 1 0
    # The legacy endpoint only lists tags for a library.
    shows=$(get "/UserViews?userId=$uid" | jq -r '[.Items[] | select(.CollectionType == "tvshows")][0].Id')
    expect "Tag in /Items/Filters" "$(listed "/Items/Filters?userId=$uid&parentId=$shows&includeItemTypes=Series" "$TAG" '.Tags[]')" 1 0
    expect "Tag in /Items/Filters2" "$(listed "/Items/Filters2?userId=$uid" "$TAG" '.Tags[]?')" 1 0
    for name in MOVIE EXTRA SERIES EPISODE; do
        id=TAGGED_$name
        expect "GET /Items/{tagged ${name,,}}" "$(code "/Items/${!id}?userId=$uid")" 200 404
    done
    for name in MOVIE EXTRA EPISODE; do
        id=TAGGED_$name
        expect "Anonymous stream, ${name,,}" "$(curl -s -o /dev/null -w '%{http_code}' -r 0-0 "$JF_URL/Videos/${!id}/stream?static=true")" 206 404
    done
fi

if ((leaks > 0 || broken > 0 || bypasses > 0 || failures > 0)); then
    echo "FAILED: $leaks stream(s) served a file that is not offered, $broken listed item(s) inaccessible," \
        "$bypasses restriction(s) bypassed, $failures unexpected row(s)" >&2
    exit 1
fi
