#!/usr/bin/env bash
set -euo pipefail

root=${1:-}
if [[ -z "$root" ]]; then
    echo "Usage: make-media.sh <directory>" >&2
    exit 1
fi

here=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)

clip() {
    local path=$1 size=$2
    mkdir -p "$(dirname "$path")"
    [[ -f "$path" ]] && return 0
    ffmpeg -loglevel error -y -f lavfi -i "testsrc2=size=$size:rate=1:duration=2" \
        -c:v libx264 -preset ultrafast -crf 40 -pix_fmt yuv420p "$path"
}

# Ranges are told apart by the color tags of the stream and, for Dolby Vision, by a configuration box.
range_clip() {
    local path=$1 transfer=$2 profile=${3:-} compat=${4:-} tmp
    mkdir -p "$(dirname "$path")"
    [[ -f "$path" ]] && return 0
    tmp="${path%.*}.tmp.${path##*.}"
    ffmpeg -loglevel error -y -f lavfi -i "testsrc2=size=1280x720:rate=1:duration=2" \
        -vf "setparams=color_primaries=bt2020:color_trc=$transfer:colorspace=bt2020nc" \
        -c:v libx265 -preset ultrafast -x265-params log-level=error -pix_fmt yuv420p10le -tag:v hvc1 "$tmp"
    [[ -z "$profile" ]] || python3 -I "$here/add-dovi-box.py" "$tmp" "$profile" "$compat"
    mv "$tmp" "$path"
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
# Ember: only exists in Dolby Vision profile 5. Lantern: a standard version + a Dolby Vision 8.1 one.
range_clip "$root/movies/Ember (2022)/Ember (2022).mp4" smpte2084 5 0
clip "$root/movies/Lantern (2023)/Lantern (2023) - SDR.mkv" 1920x1080
range_clip "$root/movies/Lantern (2023)/Lantern (2023) - DV.mp4" smpte2084 8 1
# Meadow (HDR10) and Harbor (HLG): ranges no local rule blocks.
range_clip "$root/movies/Meadow (2017)/Meadow (2017).mkv" smpte2084
range_clip "$root/movies/Harbor (2016)/Harbor (2016).mkv" arib-std-b67
# Obsidian Show is all 4K, Daylight Show is the 1080p control.
clip "$root/shows/Obsidian Show (2022)/Season 01/Obsidian Show (2022) S01E01.mkv" 3840x2160
clip "$root/shows/Obsidian Show (2022)/Season 01/Obsidian Show (2022) S01E02.mkv" 3840x2160
clip "$root/shows/Daylight Show (2021)/Season 01/Daylight Show (2021) S01E01.mkv" 1920x1080

# Tags: Juniper carries one on its second version only, and has a trailer. Nettle Show carries it on the series.
clip "$root/movies/Juniper (2015)/Juniper (2015) - 1080p.mkv" 1920x1080
clip "$root/movies/Juniper (2015)/Juniper (2015) - 720p.mkv" 1280x720
clip "$root/movies/Juniper (2015)/trailers/Teaser.mkv" 640x360
cat >"$root/movies/Juniper (2015)/Juniper (2015) - 720p.nfo" <<'NFO'
<movie>
  <title>Juniper</title>
  <tag>Secret-Tag</tag>
</movie>
NFO
clip "$root/shows/Nettle Show (2020)/Season 01/Nettle Show (2020) S01E01.mkv" 1280x720
cat >"$root/shows/Nettle Show (2020)/tvshow.nfo" <<'NFO'
<tvshow>
  <title>Nettle Show</title>
  <tag>Secret-Tag</tag>
</tvshow>
NFO

# Tamarind Show: every episode in 1080p and 4K, the 4K one being the secondary version.
for episode in 01 02 03; do
    base="$root/shows/Tamarind Show (2019)/Season 01/Tamarind Show (2019) S01E$episode"
    clip "$base - Bluray.mkv" 1920x1080
    clip "$base - Remux.mkv" 3840x2160
done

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
