using MediaBrowser.Controller.Entities;

namespace Jellyfin.Plugin.Doorman.Index;

internal static class VersionQuery
{
    // A query answering one row per version, extras included. By default the core does not:
    // versions merged by hand (MergeVersions) carry a PrimaryVersionId; local versions ("Movie - 1080p.mkv" next to
    // "Movie - 2160p.mkv") are linked to their primary through OwnerId and dropped from general queries; and rows are
    // grouped by presentation key. Seeing only the 4K primary would hide a movie that also has a 1080p version.
    public static InternalItemsQuery EveryVersion() => new()
    {
        IncludeAlternateVersions = true,
        IncludeOwnedItems = true,
        GroupByPresentationUniqueKey = false,
    };
}
