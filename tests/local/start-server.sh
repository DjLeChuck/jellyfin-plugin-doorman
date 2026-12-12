#!/usr/bin/env bash
set -euo pipefail

root=$(git rev-parse --show-toplevel)
srv=$root/.dev/server
plugin=$root/Jellyfin.Plugin.NetworkAccess/bin/Release/net10.0/Jellyfin.Plugin.NetworkAccess.dll
if [[ ! -f "$plugin" ]]; then
    echo "Plugin not built: run 'dotnet build -c Release' in Jellyfin.Plugin.NetworkAccess" >&2
    exit 1
fi

dest=$srv/data/plugins/NetworkAccess_0.1.0.0
mkdir -p "$srv/data/plugins" "$srv/config" "$srv/cache" "$srv/log"
# Drop any previous version folder: Jellyfin would load both.
find "$srv/data/plugins" -maxdepth 1 -name 'NetworkAccess_*' -exec rm -rf {} +
mkdir -p "$dest"
cp "$plugin" "$dest/"

# Packaged builds (the Nix wrapper, for one) already pass --ffmpeg and --webdir, and Jellyfin
# rejects an option given twice. Add them here if your jellyfin binary does not.
exec jellyfin --datadir "$srv/data" --configdir "$srv/config" --cachedir "$srv/cache" --logdir "$srv/log"
