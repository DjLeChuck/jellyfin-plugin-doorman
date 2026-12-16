#!/usr/bin/env bash
set -euo pipefail

# Always through the loopback address: it stays on the LAN whatever the subnets are, so this
# script cannot lock itself out. To look remote, add a bogus LAN subnet and reach the server
# through the machine's own non-loopback address.
base=http://127.0.0.1:8096
user=${JF_USER:-test}
root=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
pass=${JF_PASS:-$(<"$root/.dev/password")}
client='MediaBrowser Client="dm-lan", Device="cli", DeviceId="dm-lan", Version="0.1"'

case "${1:-}" in
    bogus) subnets='["10.255.255.0/24"]' ;;
    reset) subnets='[]' ;;
    *)
        echo "Usage: set-lan.sh bogus|reset" >&2
        exit 1
        ;;
esac

token=$(curl -sSf -X POST -H 'Content-Type: application/json' -H "Authorization: $client" \
    -d "$(printf '{"Username":"%s","Pw":"%s"}' "$user" "$pass")" "$base/Users/AuthenticateByName" | jq -r .AccessToken)
h="Authorization: $client, Token=\"$token\""

curl -sSf -H "$h" "$base/System/Configuration/network" |
    jq --argjson s "$subnets" '.LocalNetworkSubnets = $s' |
    curl -sSf -o /dev/null -w 'HTTP %{http_code}\n' -X POST -H "$h" -H 'Content-Type: application/json' \
        -d @- "$base/System/Configuration/network"
