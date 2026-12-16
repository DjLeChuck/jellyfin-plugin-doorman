#!/usr/bin/env bash
set -euo pipefail

root=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
db=$root/.dev/server/data/data/jellyfin.db
n4k=${1:-}
nhd=${2:-}
if [[ -z "$n4k" || -z "$nhd" ]]; then
    echo "Usage: inflate-db.sh <4K count> <1080p count>" >&2
    exit 1
fi

# Cloning rows is the only practical way to get tens of thousands of items: scanning that
# many files would take hours. The server must be stopped.
clone() {
    local model=$1 prefix=$2 count=$3
    # A recursive CTE always yields its seed row, so zero has to be handled explicitly.
    ((count > 0)) || return 0
    sqlite3 "$db" <<SQL
CREATE TEMP TABLE m AS SELECT * FROM BaseItems WHERE Path LIKE '%/$model (%' AND Type LIKE '%Movie' LIMIT 1;
INSERT INTO BaseItems
SELECT
    upper(hex(randomblob(4)) || '-' || hex(randomblob(2)) || '-' || hex(randomblob(2)) || '-' || hex(randomblob(2)) || '-' || hex(randomblob(6))),
    Album, AlbumArtists, Artists, Audio, ChannelId, 'bulk $prefix ' || n, CommunityRating, CriticRating, CustomRating,
    Data, DateCreated, DateLastMediaAdded, DateLastRefreshed, DateLastSaved, DateModified, EndDate, EpisodeTitle,
    ExternalId, ExternalSeriesId, ExternalServiceId, ExtraType, ForcedSortName, Genres, Height, IndexNumber,
    InheritedParentalRatingSubValue, InheritedParentalRatingValue, IsFolder, IsInMixedFolder, IsLocked, IsMovie,
    IsRepeat, IsSeries, IsVirtualItem, LUFS, MediaType, 'Bulk $prefix ' || n, NormalizationGain, OfficialRating,
    OriginalLanguage, OriginalTitle, Overview, OwnerId, ParentId, ParentIndexNumber,
    '/bulk/$prefix/' || n || '.mkv', PreferredMetadataCountryCode, PreferredMetadataLanguage, PremiereDate,
    lower(hex(randomblob(16))), PrimaryVersionId, ProductionLocations, ProductionYear, RunTimeTicks, SeasonId,
    SeasonName, SeriesId, SeriesName, SeriesPresentationUniqueKey, ShowId, Size, 'bulk $prefix ' || n, StartDate,
    Studios, Tagline, Tags, TopParentId, TotalBitrate, Type, UnratedType, Width
FROM m, (WITH RECURSIVE c(n) AS (SELECT 1 UNION ALL SELECT n + 1 FROM c WHERE n < $count) SELECT n FROM c);
SQL
}

clone Sapphire 4k "$n4k"
clone Daylight hd "$nhd"
sqlite3 "$db" "select count(*) from BaseItems"
