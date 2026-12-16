#!/usr/bin/env bash
# Inventory of the server's API, to run at least when the Jellyfin version changes.
# 1. Compares the operations of its OpenAPI with tests/endpoints.txt: a new one must be looked at.
# 2. Calls every GET from a remote zone, as an ordinary user and anonymously, and reports the answers that show
#    something the rules of provision.sh hide.
#
# Needs a provisioned server, the variables printed by provision.sh, and JF_URL on a remote address (see set-lan.sh).
# "endpoints.sh --write" rewrites the list, keeping the notes of the endpoints already there.
set -euo pipefail

root=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
list=$root/tests/endpoints.txt
: "${JF_URL:?}" "${JF_USER:?}" "${JF_PASS:?}" "${UHD_ONLY:?}" "${HIDDEN_ITEM:?}" "${HIDDEN_LIB:?}" "${DV_ONLY:?}"
: "${TAGGED_MOVIE:?}" "${TAGGED_EXTRA:?}" "${TAGGED_SERIES:?}" "${TAGGED_EPISODE:?}"

work=$(mktemp -d)
viewer_id=
client='MediaBrowser Client="dm-endpoints", Device="cli", DeviceId="dm-endpoints", Version="0.1"'

sign_in() {
    curl -sSf -X POST "$JF_URL/Users/AuthenticateByName" -H "Authorization: $client" -H 'Content-Type: application/json' \
        -d "$(jq -cn --arg u "$1" --arg p "$2" '{Username: $u, Pw: $p}')"
}

admin="Authorization: $client, Token=\"$(sign_in "$JF_USER" "$JF_PASS" | jq -r .AccessToken)\""

# shellcheck disable=SC2329 # run by the trap
cleanup() {
    [[ -z "$viewer_id" ]] || curl -s -o /dev/null -X DELETE -H "$admin" "$JF_URL/Users/$viewer_id" || true
    rm -rf "$work"
}
trap cleanup EXIT

curl -sSf -o "$work/openapi.json" "$JF_URL/api-docs/openapi.json"

# --- 1. The inventory.
jq -r '.paths | to_entries[] | .key as $path | .value | keys[] | select(IN("get", "post", "put", "delete", "patch", "head"))
    | "\(ascii_upcase) \($path)"' "$work/openapi.json" | LC_ALL=C sort >"$work/current"
touch "$list"
sed -n 's/^\([A-Z]* [^ #]*\).*/\1/p' "$list" | LC_ALL=C sort >"$work/listed"

if [[ "${1:-}" == --write ]]; then
    {
        sed -n '/^#/p' "$list"
        awk 'FILENAME == ARGV[1] { if ($0 !~ /^#/) note[$1 " " $2] = $0; next } { print ($0 in note ? note[$0] : $0) }' \
            "$list" "$work/current"
    } >"$work/list"
    cp "$work/list" "$list"
    cp "$work/current" "$work/listed"
fi

failures=0
if ! diff "$work/listed" "$work/current" >"$work/diff"; then
    echo "== The API differs from tests/endpoints.txt (< gone, > new)"
    grep '^[<>]' "$work/diff"
    failures=1
fi

# --- 2. What the remote zone gets to see.
viewer=dm-viewer-$RANDOM
password=$(head -c 18 /dev/urandom | base64 | tr '+/' '-_')
viewer_id=$(curl -sSf -X POST "$JF_URL/Users/New" -H "$admin" -H 'Content-Type: application/json' \
    -d "$(jq -cn --arg u "$viewer" --arg p "$password" '{Name: $u, Password: $p}')" | jq -r .Id)
token="Authorization: $client, Token=\"$(sign_in "$viewer" "$password" | jq -r .AccessToken)\""

# A remote client is what is tested: on the LAN everything shows, and the scan would mean nothing.
if [[ $(curl -s -o /dev/null -w '%{http_code}' -H "$token" "$JF_URL/Items/$UHD_ONLY?userId=$viewer_id") != 404 ]]; then
    echo "JF_URL is not seen as remote, or the rules are missing" >&2
    exit 1
fi

# Titles and ids of what is hidden, ids with and without dashes.
hidden=("$UHD_ONLY" "$HIDDEN_ITEM" "$HIDDEN_LIB" "$DV_ONLY" "$TAGGED_MOVIE" "$TAGGED_EXTRA" "$TAGGED_SERIES" "$TAGGED_EPISODE")
{
    printf '%s\n' Sapphire Marmalade Pelican Juniper 'Nettle Show' 'Obsidian Show' Ember Panorama Teaser Secretgenre Secretactor
    for id in "${hidden[@]}"; do
        printf '%s\n' "$id" "${id:0:8}-${id:8:4}-${id:12:4}-${id:16:4}-${id:20}"
    done
} >"$work/markers"
all=$(IFS=,; echo "${hidden[*]}")

# One line per call: the operation, then the URL. Catalogue queries name no hidden item, the others name each in turn,
# wherever the endpoint takes an id.
jq -r --arg user "$viewer_id" --arg all "$all" --arg lib "$HIDDEN_LIB" \
    --argjson targets "$(jq -cn '$ARGS.positional' --args "$UHD_ONLY" "$HIDDEN_ITEM" "$HIDDEN_LIB" "$TAGGED_SERIES" "$TAGGED_EPISODE")" '
    def filler($name; $id):
        ($name | ascii_downcase) as $n
        | if $n == "userid" then $user
          elif ($n | test("id$")) and ($n | test("item|video|source|series|season|parent|album|artist")) then $id
          elif $n == "id" then $id
          elif $n | test("container") then "mkv"
          elif $n | test("imagetype|^type$") then "Primary"
          elif $n | test("format") then "srt"
          elif $n | test("genre") then "Secretgenre"
          elif $n | test("^name$|person") then "Secretactor"
          elif $n == "year" then "2020"
          else "0" end;
    def call($op; $path; $params; $id; $extra):
        (reduce ($params[] | select(.in == "path")) as $p ($path; sub("\\{" + $p.name + "\\}"; filler($p.name; $id)))) as $url
        | ([$params[] | select(.in == "query") | .name
              | select(IN("userId", "container", "segmentContainer", "mediaSourceId"))
              | . + "=" + filler(.; $id)]
           + [$params[] | select(.in == "query" and .name == "recursive") | "recursive=true"]
           + $extra | join("&")) as $query
        | "\($op)\t\($url)?\($query)";
    .paths | to_entries[] | .key as $path | select(.value.get) | (.value.get.parameters // []) as $params
    | "GET \($path)" as $op
    # A filter narrows the answer: a catalogue query goes without any, then with each one.
    | ([[]]
       + (if any($params[]; .name == "ids") then [["ids=" + $all]] else [] end)
       + (if any($params[]; .name == "searchTerm") then [["searchTerm=a"], ["searchTerm=e"]] else [] end)) as $filters
    | ($targets[] as $id | $filters[] as $filter | call($op; $path; $params; $id; $filter)),
      (if any($params[]; .name == "parentId") then call($op; $path; $params; $lib; ["parentId=" + $lib]) else empty end)
    ' "$work/openapi.json" | LC_ALL=C sort -u >"$work/calls"

: >"$work/leaks"
: >"$work/unsearched"
answered=0
while IFS=$'\t' read -r op url; do
    for who in user anonymous; do
        auth=()
        [[ $who == anonymous ]] || auth=(-H "$token")
        # curl leaves the file as it was when nothing comes: the previous answer must not be searched again.
        : >"$work/body"
        # Some endpoints stream or never answer: what came within the delay is still searched.
        status=0
        code=$(curl -s -o "$work/body" -m 10 --max-filesize 5000000 -w '%{http_code}' "${auth[@]}" "$JF_URL$url") || status=$?
        [[ "$code" == 2* ]] || continue
        # 63: over the size limit.
        if ((status == 63)); then
            printf '%s\t%s\t%s\n' "$op" "$who" "$url" >>"$work/unsearched"
            continue
        fi
        answered=$((answered + 1))
        # An id the request itself named proves nothing when the answer only repeats it.
        found=$(grep -aowiFf "$work/markers" "$work/body" | tr '[:upper:]' '[:lower:]' | LC_ALL=C sort -u |
            while read -r marker; do
                grep -qiF -- "$marker" <<<"$url" || echo "$marker"
            done | paste -sd, || true)
        [[ -z "$found" ]] || printf '%s\t%s\t%s\t%s\n' "$op" "$who" "$url" "$found" >>"$work/leaks"
    done
done <"$work/calls"

echo "== $(wc -l <"$work/calls") URLs called, as a user and anonymously: $answered answers searched"
if [[ -s "$work/unsearched" ]]; then
    failures=1
    echo "== Answers too large to be searched"
    cut -f1-3 "$work/unsearched" | head
fi

# A leak is accepted marker by marker: "# known(marker,other): why". Anything else the same operation shows fails.
while IFS= read -r op; do
    note=$(grep -m1 -F -- "$op # known(" "$list" || true)
    accepted=$(sed -n 's/.* # known(\([^)]*\)).*/\1/p' <<<"$note" | tr '[:upper:]' '[:lower:]')
    new=$(awk -F'\t' -v op="$op" -v accepted="$accepted" '
        BEGIN { split(accepted, list, ","); for (i in list) known[list[i]] = 1 }
        $1 == op {
            n = split($4, found, ",")
            rest = ""
            for (i = 1; i <= n; i++) if (!(found[i] in known)) rest = rest (rest == "" ? "" : ",") found[i]
            if (rest != "") print "         " $2 " " $3 " -> " rest
        }' "$work/leaks")
    if [[ -z "$new" ]]; then
        echo "known  $note"
    else
        failures=1
        echo "LEAK   $op"
        head -4 <<<"$new"
    fi
done < <(cut -f1 "$work/leaks" | LC_ALL=C sort -u)

exit "$failures"
