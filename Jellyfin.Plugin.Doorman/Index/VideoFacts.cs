using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using Jellyfin.Plugin.Doorman.Configuration;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;

namespace Jellyfin.Plugin.Doorman.Index;

// A series, season, collection or folder that a rule may hide for its tags, whatever it holds.
public sealed record ContainerFacts(Guid Id, IReadOnlySet<string> Tags, IReadOnlyList<Guid> Libraries);

// What the rules need to know about one version, collected once per build and shared by every profile.
public sealed record VideoFacts(Guid Id, Guid? PrimaryVersionId, Guid ParentId, int Width, int Height, Guid SeasonId, Guid SeriesId, bool IsEpisode)
{
    // Only filled in for the libraries a rule names: an item does not know its library.
    public IReadOnlyList<Guid> Libraries { get; init; } = [];

    // The extra of another item, such as a trailer, when it has no primary version.
    public Guid OwnerId { get; init; }

    // The cleaned tags named by a rule that reach this version.
    public IReadOnlySet<string> Tags { get; init; } = FrozenSet<string>.Empty;

    // Only read when a rule blocks ranges. Null: SDR or unknown, which no rule blocks.
    public VideoRangeCategory? Range { get; init; }

    public static VideoFacts From(Video video)
    {
        ArgumentNullException.ThrowIfNull(video);
        var episode = video as Episode;
        return new VideoFacts(video.Id, video.PrimaryVersionId, video.ParentId, video.Width, video.Height, episode?.SeasonId ?? Guid.Empty, episode?.SeriesId ?? Guid.Empty, episode is not null)
        {
            OwnerId = video.OwnerId,
        };
    }
}
