using System;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;

namespace Jellyfin.Plugin.NetworkAccess.Index;

// What the rules need to know about one version, collected once per build and shared by every profile.
public sealed record VideoFacts(Guid Id, Guid? PrimaryVersionId, Guid ParentId, int Width, int Height, Guid SeasonId, Guid SeriesId, bool IsEpisode)
{
    public static VideoFacts From(Video video)
    {
        ArgumentNullException.ThrowIfNull(video);
        var episode = video as Episode;
        return new VideoFacts(video.Id, video.PrimaryVersionId, video.ParentId, video.Width, video.Height, episode?.SeasonId ?? Guid.Empty, episode?.SeriesId ?? Guid.Empty, episode is not null);
    }
}
