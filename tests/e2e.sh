#!/usr/bin/env bash
set -euo pipefail

# Authenticate with JF_TOKEN (an existing user token, for SSO accounts) or with JF_USER + JF_PASS.
required=(JF_URL UHD_ONLY MIXED MIXED_4K SEARCH)
[[ -n "${JF_TOKEN:-}" ]] || required+=(JF_USER JF_PASS)
for v in "${required[@]}"; do
    if [[ -z "${!v:-}" ]]; then
        echo "Missing variable: $v" >&2
        exit 1
    fi
done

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

echo "== Catalog"
row "Movies + series (TotalRecordCount)" "$(get "/Items?userId=$uid&Recursive=true&IncludeItemTypes=Movie,Series&Limit=0" | jq .TotalRecordCount)"
row "4K-only movie in /Items" "$(get "/Items?userId=$uid&Recursive=true&IncludeItemTypes=Movie&Fields=MediaSources" | jq --arg id "$UHD_ONLY" '[.Items[] | select(.Id == $id)] | length')"
row "4K-only movie in Latest" "$(get "/Items/Latest?userId=$uid&Limit=200" | jq --arg id "$UHD_ONLY" '[.[] | select(.Id == $id)] | length')"
row "Search \"$SEARCH\"" "$(get "/Search/Hints?userId=$uid&searchTerm=$SEARCH" | jq --arg id "$UHD_ONLY" '[.SearchHints[] | select(.Id == $id)] | length')"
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
row "GET /Items/{4K-only}" "$(code "/Items/$UHD_ONLY?userId=$uid")"
if [[ -n "${COLLECTION:-}" ]]; then
    row "GET /Items/{4K collection}" "$(code "/Items/$COLLECTION?userId=$uid")"
    row "4K collection in BoxSets" "$(get "/Items?userId=$uid&Recursive=true&IncludeItemTypes=BoxSet" | jq --arg id "$COLLECTION" '[.Items[] | select(.Id == $id)] | length')"
fi
sources=$(get "/Items/$MIXED?userId=$uid" | jq -c '.MediaSources // []')
row "Mixed movie sources (item)" "$(jq length <<<"$sources")"
row "Mixed movie sources (PlaybackInfo)" "$(curl -s -X POST -H "$h" -H 'Content-Type: application/json' -d '{}' "$JF_URL/Items/$MIXED/PlaybackInfo?userId=$uid" | jq '.MediaSources | length')"

echo "== Playback"
# Whatever the zone, a served file must be one of the sources this client is offered. A status code
# alone would not tell a 1080p file from the 4K one.
leaks=0
stream() {
    local status size name
    read -r status size < <(served "$2")
    if [[ "$status" != 20? ]]; then
        row "$1" "$status"
        return
    fi
    name=$(jq -r --arg size "$size" 'map(select((.Size | tostring) == $size))[0].Name // empty' <<<"$sources")
    if [[ -z "$name" ]]; then
        leaks=$((leaks + 1))
        name="LEAK? not an offered source"
    fi
    row "$1" "$status, $size bytes ($name)"
}

stream "Mixed stream, 4K source" "/Videos/$MIXED/stream?static=true&mediaSourceId=$MIXED_4K"
stream "Mixed stream, no source" "/Videos/$MIXED/stream?static=true"
# Jellyfin serves streams without a token: dropping it must not give more.
row "Anonymous stream, 4K source" "$(curl -s -o /dev/null -w '%{http_code}' -r 0-0 "$JF_URL/Videos/$MIXED/stream?static=true&mediaSourceId=$MIXED_4K")"
row "Download 4K version" "$(code "/Items/$MIXED_4K/Download")"
row "Download 4K-only movie" "$(code "/Items/$UHD_ONLY/Download")"

# Routing also accepts a trailing slash: it must not give more than the plain path.
bypasses=0
for endpoint in Download File; do
    plain=$(code "/Items/$MIXED_4K/$endpoint")
    slashed=$(code "/Items/$MIXED_4K/$endpoint/")
    [[ "$plain" == "$slashed" ]] || bypasses=$((bypasses + 1))
    row "$endpoint 4K version, trailing slash" "$slashed (plain path: $plain)"
done

# MIXED_COLLECTION holds a 4K-only movie and an allowed one: browsing it must show what a recursive query shows.
if [[ -n "${MIXED_COLLECTION:-}" ]]; then
    echo "== Browsing"
    ids() { get "/Items?userId=$uid&parentId=$MIXED_COLLECTION$1" | jq -c '[.Items[].Id] | sort'; }
    recursive=$(ids "&recursive=true")
    browsed=$(ids "")
    [[ "$browsed" == "$recursive" ]] || bypasses=$((bypasses + 1))
    row "Items in the mixed collection" "$(jq length <<<"$browsed") (recursive query: $(jq length <<<"$recursive"))"
fi

# A rule on video ranges: DV_ONLY only exists in a blocked range, DV_MIXED has one other version, DV_SOURCE is its
# blocked one. HDR_KEPT lists movies in ranges no rule blocks.
if [[ -n "${DV_ONLY:-}" ]]; then
    echo "== Video ranges"
    row "Blocked-range movie in /Items" "$(get "/Items?userId=$uid&Recursive=true&IncludeItemTypes=Movie" | jq --arg id "$DV_ONLY" '[.Items[] | select(.Id == $id)] | length')"
    row "GET /Items/{blocked-range movie}" "$(code "/Items/$DV_ONLY?userId=$uid")"
    row "Stream blocked-range movie" "$(code "/Videos/$DV_ONLY/stream?static=true")"
    row "Anonymous stream" "$(curl -s -o /dev/null -w '%{http_code}' -r 0-0 "$JF_URL/Videos/$DV_ONLY/stream?static=true")"
    row "Download blocked-range movie" "$(code "/Items/$DV_ONLY/Download")"
    sources=$(get "/Items/$DV_MIXED?userId=$uid" | jq -c '.MediaSources // []')
    row "Mixed movie sources (item)" "$(jq length <<<"$sources")"
    row "Mixed movie sources (PlaybackInfo)" "$(curl -s -X POST -H "$h" -H 'Content-Type: application/json' -d '{}' "$JF_URL/Items/$DV_MIXED/PlaybackInfo?userId=$uid" | jq '.MediaSources | length')"
    stream "Mixed stream, blocked source" "/Videos/$DV_MIXED/stream?static=true&mediaSourceId=$DV_SOURCE"
    stream "Mixed stream, no source" "/Videos/$DV_MIXED/stream?static=true"
    row "Anonymous stream, blocked source" "$(curl -s -o /dev/null -w '%{http_code}' -r 0-0 "$JF_URL/Videos/$DV_MIXED/stream?static=true&mediaSourceId=$DV_SOURCE")"
    row "Download blocked version" "$(code "/Items/$DV_SOURCE/Download")"
    for id in ${HDR_KEPT:-}; do
        row "GET /Items/{other range}" "$(code "/Items/$id?userId=$uid")"
    done
fi

# A library hidden by a rule: all of these are non-zero or 20x on the LAN, and zero or 404 where it is hidden.
if [[ -n "${HIDDEN_LIB:-}" ]]; then
    echo "== Hidden library"
    count() { get "$1" | jq --arg v "$2" "[$3 | select(. == \$v)] | length"; }
    row "Library in My Media" "$(count "/UserViews?userId=$uid" "$HIDDEN_LIB" '.Items[].Id')"
    row "Video in /Items" "$(count "/Items?userId=$uid&Recursive=true&IncludeItemTypes=Video" "$HIDDEN_ITEM" '.Items[].Id')"
    row "Video in Latest" "$(count "/Items/Latest?userId=$uid&Limit=200" "$HIDDEN_ITEM" '.[].Id')"
    row "Search \"$HIDDEN_SEARCH\"" "$(count "/Search/Hints?userId=$uid&searchTerm=$HIDDEN_SEARCH" "$HIDDEN_ITEM" '.SearchHints[].Id')"
    row "Genre \"$HIDDEN_GENRE\"" "$(count "/Genres?userId=$uid" "$HIDDEN_GENRE" '.Items[].Name')"
    row "GET /Items/{library}" "$(code "/Items/$HIDDEN_LIB?userId=$uid")"
    row "GET /Items?parentId={library}" "$(code "/Items?userId=$uid&parentId=$HIDDEN_LIB")"
    # Binding takes the first value of a repeated parameter: it must not give more than a single one.
    plain=$(code "/Genres?userId=$uid&parentId=$HIDDEN_LIB")
    repeated=$(code "/Genres?userId=$uid&parentId=$HIDDEN_LIB&parentId=x")
    [[ "$plain" == "$repeated" ]] || bypasses=$((bypasses + 1))
    row "Genres of the library, repeated id" "$repeated (single id: $plain)"
    row "GET /Items/{video}" "$(code "/Items/$HIDDEN_ITEM?userId=$uid")"
    row "Stream video" "$(code "/Videos/$HIDDEN_ITEM/stream?static=true")"
    row "Anonymous stream" "$(curl -s -o /dev/null -w '%{http_code}' -r 0-0 "$JF_URL/Videos/$HIDDEN_ITEM/stream?static=true")"
    row "Download video" "$(code "/Items/$HIDDEN_ITEM/Download")"
    row "Anonymous library image" "$(curl -s -o /dev/null -w '%{http_code}' "$JF_URL/Items/$HIDDEN_LIB/Images/Primary")"
fi

# A series with 1080p and 4K versions, watched in 4K: NEXT_UP_4K is the 4K version of the next episode, listed as
# such on the LAN only. RESUME_4K is a 4K version with a playback position: it stays listed, to keep the position.
if [[ -n "${VERSIONED_SERIES:-}" ]]; then
    echo "== Watched in 4K"
    next=$(get "/Shows/NextUp?userId=$uid&seriesId=$VERSIONED_SERIES" | jq -r '.Items[0].Id // "none"')
    row "Next episode listed" "$([[ "$next" != none ]] && echo 1 || echo 0)"
    row "Next episode is the 4K version" "$([[ "$next" == "$NEXT_UP_4K" ]] && echo 1 || echo 0)"
    row "GET /Items/{next episode}" "$(code "/Items/$next?userId=$uid")"
    # What the web client sends when playing that card: the card id as the wanted source.
    row "Sources offered to play that card" "$(curl -s -X POST -H "$h" -H 'Content-Type: application/json' -d "{\"MediaSourceId\":\"$RESUME_4K\"}" "$JF_URL/Items/$RESUME_4K/PlaybackInfo?userId=$uid" | jq '.MediaSources | length')"
    row "4K version in Continue watching" "$(get "/UserItems/Resume?userId=$uid&MediaTypes=Video" | jq --arg id "$RESUME_4K" '[.Items[] | select(.Id == $id)] | length')"
fi

# A tag hidden by a rule: a movie with versions, its extra, a series and one of its episodes. All of these are
# non-zero or 20x on the LAN, and zero or 404 where the tag is hidden.
if [[ -n "${TAGGED_MOVIE:-}" ]]; then
    echo "== Hidden tag"
    listed() { get "$1" | jq --arg v "$2" "[$3 | select(. == \$v)] | length"; }
    row "Movie in /Items" "$(listed "/Items?userId=$uid&Recursive=true&IncludeItemTypes=Movie" "$TAGGED_MOVIE" '.Items[].Id')"
    row "Series in /Items" "$(listed "/Items?userId=$uid&Recursive=true&IncludeItemTypes=Series" "$TAGGED_SERIES" '.Items[].Id')"
    row "Episode in /Items" "$(listed "/Items?userId=$uid&Recursive=true&IncludeItemTypes=Episode" "$TAGGED_EPISODE" '.Items[].Id')"
    # The legacy endpoint only lists tags for a library.
    shows=$(get "/UserViews?userId=$uid" | jq -r '[.Items[] | select(.CollectionType == "tvshows")][0].Id')
    row "Tag in /Items/Filters" "$(listed "/Items/Filters?userId=$uid&parentId=$shows&includeItemTypes=Series" "$TAG" '.Tags[]')"
    row "Tag in /Items/Filters2" "$(listed "/Items/Filters2?userId=$uid" "$TAG" '.Tags[]?')"
    for name in MOVIE EXTRA SERIES EPISODE; do
        id=TAGGED_$name
        row "GET /Items/{tagged ${name,,}}" "$(code "/Items/${!id}?userId=$uid")"
    done
    for name in MOVIE EXTRA EPISODE; do
        id=TAGGED_$name
        row "Anonymous stream, ${name,,}" "$(curl -s -o /dev/null -w '%{http_code}' -r 0-0 "$JF_URL/Videos/${!id}/stream?static=true")"
    done
fi

if ((leaks > 0 || broken > 0 || bypasses > 0)); then
    echo "FAILED: $leaks stream(s) served a file that is not offered, $broken listed item(s) inaccessible," \
        "$bypasses restriction(s) bypassed" >&2
    exit 1
fi
