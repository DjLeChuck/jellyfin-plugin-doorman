using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Data.Enums;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Plugin.NetworkAccess.Configuration;
using Jellyfin.Plugin.NetworkAccess.Index;
using Jellyfin.Plugin.NetworkAccess.Policy;
using Xunit;

namespace Jellyfin.Plugin.NetworkAccess.Tests;

public class VideoRangeTests
{
    [Theory]
    [InlineData(null, "smpte2084", null, VideoRangeCategory.Hdr10)]
    [InlineData(null, "arib-std-b67", null, VideoRangeCategory.Hlg)]
    [InlineData(null, "bt709", null, null)]
    [InlineData(null, null, null, null)]
    [InlineData(5, "smpte2084", 0, VideoRangeCategory.DolbyVision)]
    [InlineData(8, "smpte2084", 1, VideoRangeCategory.DolbyVisionWithFallback)]
    [InlineData(8, "arib-std-b67", 4, VideoRangeCategory.DolbyVisionWithFallback)]
    [InlineData(8, null, 2, VideoRangeCategory.DolbyVisionWithFallback)]
    [InlineData(7, "smpte2084", 6, VideoRangeCategory.DolbyVisionWithFallback)]
    public void RangeIsDerivedFromTheStream(int? profile, string? transfer, int? compatibility, VideoRangeCategory? expected)
    {
        var id = Guid.NewGuid();
        var stream = Stream(id, 0, transfer);
        stream.DvProfile = profile;
        stream.DvBlSignalCompatibilityId = compatibility;
        stream.RpuPresentFlag = profile is null ? null : 1;
        stream.BlPresentFlag = profile is null ? null : 1;
        stream.ColorSpace = "bt2020nc";
        stream.ColorPrimaries = "bt2020";

        var ranges = VideoRanges.Read(new[] { stream }.AsQueryable());

        Assert.Equal(expected, ranges.TryGetValue(id, out var range) ? range : null);
    }

    [Fact]
    public void OnlyTheFirstVideoStreamCounts()
    {
        var id = Guid.NewGuid();
        var audio = Stream(id, 0, "smpte2084");
        audio.StreamType = MediaStreamTypeEntity.Audio;

        var ranges = VideoRanges.Read(new[] { Stream(id, 2, "arib-std-b67"), audio, Stream(id, 1, "smpte2084") }.AsQueryable());

        Assert.Equal(VideoRangeCategory.Hdr10, ranges[id]);
    }

    [Theory]
    [InlineData(VideoRangeType.HDR10Plus, VideoRangeCategory.Hdr10)]
    [InlineData(VideoRangeType.DOVIInvalid, VideoRangeCategory.DolbyVisionWithFallback)]
    [InlineData(VideoRangeType.DOVIWithELHDR10Plus, VideoRangeCategory.DolbyVisionWithFallback)]
    [InlineData(VideoRangeType.Unknown, null)]
    public void CoreTypesAreGrouped(VideoRangeType type, VideoRangeCategory? expected)
        => Assert.Equal(expected, VideoRanges.CategoryOf(type));

    [Fact]
    public void RangeRuleBlocksOnlyTheListedRanges()
    {
        var dolbyVision = Video(VideoRangeCategory.DolbyVision);
        var sdr = Video(null);
        var mixedDolbyVision = Video(VideoRangeCategory.DolbyVision);
        var mixedSdr = Video(null) with { PrimaryVersionId = mixedDolbyVision.Id };
        var hdr10 = Video(VideoRangeCategory.Hdr10);
        var rule = new RestrictionRule { Zones = [NetworkZone.Remote], VideoRanges = [VideoRangeCategory.DolbyVision] };

        var snapshot = Compute([dolbyVision, sdr, mixedDolbyVision, mixedSdr, hdr10], rule);

        Assert.Equal(new[] { dolbyVision.Id, mixedDolbyVision.Id }.Order(), snapshot.BlockedVersionIds.Order());
        Assert.Equal([dolbyVision.Id], snapshot.HiddenItemIds.AsEnumerable());
    }

    [Fact]
    public void ResolutionAndRangeAddUpWithinARule()
    {
        var uhd = Video(null) with { Width = 3840 };
        var hlg = Video(VideoRangeCategory.Hlg);
        var rule = new RestrictionRule { Zones = [NetworkZone.Remote], MinWidth = 3800, VideoRanges = [VideoRangeCategory.Hlg] };

        var snapshot = Compute([uhd, hlg, Video(null)], rule);

        Assert.Equal(new[] { uhd.Id, hlg.Id }.Order(), snapshot.HiddenItemIds.Order());
    }

    [Fact]
    public void RangeRuleLimitedToALibraryDoesNotHideIt()
    {
        var library = Guid.NewGuid();
        var sdr = Video(null) with { Libraries = [library] };
        var rule = new RestrictionRule { Zones = [NetworkZone.Remote], Libraries = [library], VideoRanges = [VideoRangeCategory.Hdr10] };

        Assert.False(RestrictionIndex.HidesLibraries(rule));
        Assert.Empty(Compute([sdr], rule).HiddenItemIds.AsEnumerable());
        Assert.Empty(RuleSelector.Validate(new PluginConfiguration { Rules = [rule] }));
    }

    private static MediaStreamInfo Stream(Guid itemId, int index, string? transfer)
        => new() { Item = null!, ItemId = itemId, StreamIndex = index, StreamType = MediaStreamTypeEntity.Video, ColorTransfer = transfer };

    private static VideoFacts Video(VideoRangeCategory? range)
        => new(Guid.NewGuid(), null, Guid.Empty, 1920, 1080, Guid.Empty, Guid.Empty, false) { Range = range };

    private static IndexSnapshot Compute(IReadOnlyCollection<VideoFacts> videos, RestrictionRule rule)
        => RestrictionIndex.Compute(videos, new Dictionary<Guid, IReadOnlyList<Guid>>(), [rule], hideEmptyParents: true);
}
