#!/usr/bin/env bash
set -euo pipefail

root=${1:-}
if [[ -z "$root" ]]; then
    echo "Usage: make-media.sh <directory>" >&2
    exit 1
fi

clip() {
    local path=$1 size=$2
    mkdir -p "$(dirname "$path")"
    [[ -f "$path" ]] && return 0
    ffmpeg -loglevel error -y -f lavfi -i "testsrc2=size=$size:rate=1:duration=2" \
        -c:v libx264 -preset ultrafast -crf 40 -pix_fmt yuv420p "$path"
}

# Titles avoid the words Jellyfin strips as release tags (UHD, HD, 4K...).

# Sapphire: only exists in 4K.
clip "$root/movies/Sapphire (2020)/Sapphire (2020).mkv" 3840x2160
# Chimera: 1080p + 4K versions in the same folder.
clip "$root/movies/Chimera (2021)/Chimera (2021) - 1080p.mkv" 1920x1080
clip "$root/movies/Chimera (2021)/Chimera (2021) - 2160p.mkv" 3840x2160
# Daylight: 1080p only, the control.
clip "$root/movies/Daylight (2019)/Daylight (2019).mkv" 1920x1080
# Panorama: 3840x1600 counts as 4K (the core's 4K bucket).
clip "$root/movies/Panorama (2018)/Panorama (2018).mkv" 3840x1600
# Obsidian Show is all 4K, Daylight Show is the 1080p control.
clip "$root/shows/Obsidian Show (2022)/Season 01/Obsidian Show (2022) S01E01.mkv" 3840x2160
clip "$root/shows/Obsidian Show (2022)/Season 01/Obsidian Show (2022) S01E02.mkv" 3840x2160
clip "$root/shows/Daylight Show (2021)/Season 01/Daylight Show (2021) S01E01.mkv" 1920x1080

# Private: a home video library that a rule hides altogether, with a folder and local metadata.
clip "$root/private/Marmalade.mkv" 1280x720
clip "$root/private/Trip/Pelican.mkv" 1280x720
cat >"$root/private/Marmalade.nfo" <<'NFO'
<movie>
  <title>Marmalade</title>
  <genre>Secretgenre</genre>
  <actor><name>Secretactor</name></actor>
</movie>
NFO
