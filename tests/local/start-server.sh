#!/usr/bin/env bash
set -euo pipefail

root=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
srv=$root/.dev/server
plugin=$root/Jellyfin.Plugin.Doorman/bin/Release/net10.0/Jellyfin.Plugin.Doorman.dll
if [[ ! -f "$plugin" ]]; then
    echo "Plugin not built: run 'dotnet build -c Release' in Jellyfin.Plugin.Doorman" >&2
    exit 1
fi

dest=$srv/data/plugins/Doorman_$(yq -r .version "$root/Jellyfin.Plugin.Doorman/build.yaml")
mkdir -p "$srv/data/plugins" "$srv/config" "$srv/cache" "$srv/log"
# Drop any previous version folder: Jellyfin would load both.
find "$srv/data/plugins" -maxdepth 1 -name 'Doorman_*' -exec rm -rf {} +
mkdir -p "$dest"
cp "$plugin" "${plugin%/*}/meta.json" "${plugin%/*}/logo.png" "$dest/"

# Packaged builds (the Nix wrapper, for one) already pass --ffmpeg and --webdir, and Jellyfin
# rejects an option given twice. Add them here if your jellyfin binary does not.
exec jellyfin --datadir "$srv/data" --configdir "$srv/config" --cachedir "$srv/cache" --logdir "$srv/log"
