using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Database.Implementations;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Plugin.Doorman.Configuration;
using Jellyfin.Plugin.Doorman.Index;
using Jellyfin.Plugin.Doorman.Policy;
using MediaBrowser.Controller.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Jellyfin.Plugin.Doorman.Tests;

// The build reads tags and video ranges from the database: run against the real model, on SQLite.
public sealed class IndexBuildTests : IDisposable
{
    private readonly Library _library = new();
    private readonly Database _database;

    public IndexBuildTests() => _database = _library.Database();

    public void Dispose() => _database.Dispose();

    [Fact]
    public void RangeRuleReadsTheStreamsOfTheDatabase()
    {
        _database.Add(context => context.MediaStreamInfos.Add(new MediaStreamInfo
        {
            Item = null!,
            ItemId = _library.HdOnly.Id,
            StreamIndex = 0,
            StreamType = MediaStreamTypeEntity.Video,
            ColorTransfer = "smpte2084",
        }));

        var snapshot = Snapshot(new RestrictionRule { VideoRanges = [VideoRangeCategory.Hdr10] });

        Assert.Equal([_library.HdOnly.Id], snapshot.HiddenItemIds.AsEnumerable());
    }

    [Fact]
    public void TagRuleReadsTheTagsOfTheDatabaseAndTheirDescendants()
    {
        var value = new ItemValue { ItemValueId = Guid.NewGuid(), Type = ItemValueType.Tags, Value = "Secret-Tag", CleanValue = "secret tag" };
        _database.Add(context =>
        {
            context.ItemValues.Add(value);
            context.ItemValuesMap.Add(new ItemValueMap { ItemId = _library.HdOnly.Id, ItemValueId = value.ItemValueId, Item = null!, ItemValue = null! });
            context.ItemValuesMap.Add(new ItemValueMap { ItemId = _library.Collection4K, ItemValueId = value.ItemValueId, Item = null!, ItemValue = null! });
            context.AncestorIds.Add(new AncestorId { ItemId = _library.Unknown.Id, ParentItemId = _library.Collection4K, Item = null!, ParentItem = null! });
        });

        var snapshot = Snapshot(new RestrictionRule { Tags = ["secret tag"] });

        // The tagged video, what sits below the tagged container, and the container itself.
        Assert.Equal(
            new[] { _library.HdOnly.Id, _library.Unknown.Id, _library.Collection4K }.Order(),
            snapshot.HiddenItemIds.Order());
    }

    [Fact]
    public void TheContentOfEveryCollectionIsReadAtOnce()
    {
        var opened = _database.Contexts;

        var snapshot = Snapshot(new RestrictionRule { MinWidth = 3800, MinHeight = 2100 });

        Assert.Contains(_library.Collection4K, snapshot.HiddenItemIds.AsEnumerable());
        Assert.DoesNotContain(_library.CollectionMixed, snapshot.HiddenItemIds.AsEnumerable());
        Assert.Equal(opened + 1, _database.Contexts);
    }

    private IndexSnapshot Snapshot(RestrictionRule rule)
    {
        rule.Zones = [NetworkZone.Remote];
        var configuration = new PluginConfiguration { Rules = [rule] };
        var libraryManager = _library.LibraryManager();

        // The shared fake answers container queries with collections, which is what the tag rule needs here.
        using var services = new ServiceCollection()
            .AddSingleton(libraryManager)
            .AddSingleton<IDbContextFactory<JellyfinDbContext>>(_database)
            .BuildServiceProvider();
        using var index = new RestrictionIndex(services, NullLogger<RestrictionIndex>.Instance, () => configuration);

        return index.SnapshotFor(NetworkZone.Remote, null, UnknownUser.AllRules);
    }
}
