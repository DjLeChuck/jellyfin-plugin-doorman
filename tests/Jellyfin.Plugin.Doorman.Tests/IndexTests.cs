using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Jellyfin.Plugin.Doorman.Configuration;
using Jellyfin.Plugin.Doorman.Index;
using Jellyfin.Plugin.Doorman.Policy;
using Xunit;
using Xunit.Abstractions;

namespace Jellyfin.Plugin.Doorman.Tests;

public class IndexTests
{
    private readonly Library _library = new();
    private readonly ITestOutputHelper _output;

    public IndexTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private IndexSnapshot Snapshot => _library.Snapshot;

    [Fact]
    public void MoviesOnlyIn4KAreHidden()
    {
        Assert.Contains(_library.UhdOnly.Id, Snapshot.HiddenItemIds.AsEnumerable());
        Assert.Contains(_library.Scope4K.Id, Snapshot.HiddenItemIds.AsEnumerable());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NestedCollectionsAreHiddenWhateverTheirOrder(bool parentFirst)
    {
        Guid parent = Guid.NewGuid(), child = Guid.NewGuid();
        KeyValuePair<Guid, IReadOnlyList<Guid>>[] entries = [new(parent, [child]), new(child, [_library.UhdOnly.Id])];
        var collections = new Dictionary<Guid, IReadOnlyList<Guid>>(parentFirst ? entries : entries.Reverse());

        var snapshot = RestrictionIndex.Compute(_library.Videos.Select(VideoFacts.From).ToList(), collections, new PluginConfiguration().Rules, hideEmptyParents: true);

        Assert.Contains(parent, snapshot.HiddenItemIds.AsEnumerable());
        Assert.Contains(child, snapshot.HiddenItemIds.AsEnumerable());
    }

    [Fact]
    public void LowerAndUnknownResolutionsStayVisible()
    {
        Assert.DoesNotContain(_library.HdOnly.Id, Snapshot.HiddenItemIds.AsEnumerable());
        Assert.DoesNotContain(_library.HdOnly.Id, Snapshot.BlockedVersionIds.AsEnumerable());
        Assert.DoesNotContain(_library.Unknown.Id, Snapshot.HiddenItemIds.AsEnumerable());
    }

    [Fact]
    public void MergedMovieKeepsItsHdVersion()
    {
        Assert.DoesNotContain(_library.MergedPrimary4K.Id, Snapshot.HiddenItemIds.AsEnumerable());
        Assert.Contains(_library.MergedPrimary4K.Id, Snapshot.BlockedVersionIds.AsEnumerable());
        Assert.DoesNotContain(_library.MergedAlt1080.Id, Snapshot.BlockedVersionIds.AsEnumerable());
        Assert.True(Snapshot.IsBlockedVersion(_library.MergedPrimary4K.Id.ToString("N")));
    }

    [Fact]
    public void LocalHdVersionUnderA4KPrimaryKeepsTheMovie()
    {
        Assert.DoesNotContain(_library.LocalMixed4K.Id, Snapshot.HiddenItemIds.AsEnumerable());
        Assert.Contains(_library.LocalMixed4K.Id, Snapshot.BlockedVersionIds.AsEnumerable());
        Assert.DoesNotContain(_library.LocalMixedAlt1080.Id, Snapshot.BlockedVersionIds.AsEnumerable());
    }

    [Fact]
    public void EmptiedSeriesSeasonsAndCollectionsAreHidden()
    {
        Assert.Contains(_library.Series4K, Snapshot.HiddenItemIds.AsEnumerable());
        Assert.Contains(_library.Season4K, Snapshot.HiddenItemIds.AsEnumerable());
        Assert.Contains(_library.Collection4K, Snapshot.HiddenItemIds.AsEnumerable());
        Assert.Contains(_library.CollectionWithSeries, Snapshot.HiddenItemIds.AsEnumerable());
        Assert.DoesNotContain(_library.SeriesMixed, Snapshot.HiddenItemIds.AsEnumerable());
        Assert.DoesNotContain(_library.SeasonMixed, Snapshot.HiddenItemIds.AsEnumerable());
        Assert.Contains(_library.Episode3.Id, Snapshot.HiddenItemIds.AsEnumerable());
        Assert.DoesNotContain(_library.CollectionMixed, Snapshot.HiddenItemIds.AsEnumerable());
        Assert.DoesNotContain(_library.CollectionEmpty, Snapshot.HiddenItemIds.AsEnumerable());
    }

    [Fact]
    public void SqlListOnlyHoldsWhatTheCoreDoesNotAlreadyExclude()
    {
        Assert.Contains(_library.LocalPair4K.Id, Snapshot.SqlExcludedIds);
        Assert.Contains(_library.LocalPairAlt4K.Id, Snapshot.HiddenItemIds.AsEnumerable());
        Assert.DoesNotContain(_library.LocalPairAlt4K.Id, Snapshot.SqlExcludedIds);
        Assert.Contains(_library.CrossLibraryAlt.Id, Snapshot.SqlExcludedIds);
        Assert.Contains(_library.Series4K, Snapshot.SqlExcludedIds);
        Assert.Contains(_library.Season4K, Snapshot.SqlExcludedIds);
        Assert.Contains(_library.Collection4K, Snapshot.SqlExcludedIds);
    }

    [Fact]
    public void SnapshotPerZoneIsBuiltThroughTheLibrary()
    {
        using var index = _library.Index();

        var remote = index.SnapshotFor(NetworkZone.Remote, Guid.NewGuid(), UnknownUser.AllRules);

        Assert.Equal(Snapshot.HiddenItemIds.Order(), remote.HiddenItemIds.Order());
        Assert.Same(remote, index.SnapshotFor("remote", Guid.NewGuid(), UnknownUser.AllRules));
        Assert.Same(IndexSnapshot.Empty, index.SnapshotFor(NetworkZone.Lan, Guid.NewGuid(), UnknownUser.AllRules));
    }

    [Fact]
    public void ApplicableRulesAddUp()
    {
        var noHd = new RestrictionRule { Zones = [NetworkZone.Remote], MinHeight = 700 };
        var rules = new PluginConfiguration().Rules.Append(noHd).ToList();

        var snapshot = RestrictionIndex.Compute(_library.Videos.Select(VideoFacts.From).ToList(), _library.Collections, rules, hideEmptyParents: true);

        Assert.Contains(_library.HdOnly.Id, snapshot.HiddenItemIds.AsEnumerable());
        Assert.Contains(_library.Scope4K.Id, snapshot.HiddenItemIds.AsEnumerable());
        Assert.DoesNotContain(_library.Unknown.Id, snapshot.HiddenItemIds.AsEnumerable());
    }

    [Theory]
    [InlineData(10_000, 0.2)]
    [InlineData(200_000, 0.3)]
    public void ComputeBench(int count, double share4K)
    {
        var series = Enumerable.Range(0, count / 200).Select(_ => Guid.NewGuid()).ToArray();
        var videos = Enumerable.Range(0, count).Select(i =>
        {
            // Spread deterministically: the 4K share of every ten videos is the requested one.
            var uhd = i % 10 < share4K * 10;
            var episode = i % 2 == 0;
            return new VideoFacts(Guid.NewGuid(), null, Guid.Empty, uhd ? 3840 : 1920, uhd ? 2160 : 1080, episode ? Guid.NewGuid() : Guid.Empty, episode ? series[(i * 7) % series.Length] : Guid.Empty, episode);
        }).ToList();

        var stopwatch = Stopwatch.StartNew();
        var snapshot = RestrictionIndex.Compute(videos, new Dictionary<Guid, IReadOnlyList<Guid>>(), new PluginConfiguration().Rules, hideEmptyParents: true);

        _output.WriteLine($"{count} videos: {stopwatch.ElapsedMilliseconds} ms, {snapshot.HiddenItemIds.Count} hidden");
        Assert.NotEmpty(snapshot.HiddenItemIds.AsEnumerable());
    }
}
