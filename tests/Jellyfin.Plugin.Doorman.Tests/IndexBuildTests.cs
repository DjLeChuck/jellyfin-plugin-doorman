using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Database.Implementations;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Database.Implementations.Locking;
using Jellyfin.Plugin.Doorman.Configuration;
using Jellyfin.Plugin.Doorman.Index;
using Jellyfin.Plugin.Doorman.Policy;
using MediaBrowser.Controller.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Jellyfin.Plugin.Doorman.Tests;

// The build reads tags and video ranges from the database: run against the real model, on SQLite.
public sealed class IndexBuildTests : IDisposable
{
    private readonly Library _library = new();
    private readonly Database _database = new();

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

    private IndexSnapshot Snapshot(RestrictionRule rule)
    {
        rule.Zones = [NetworkZone.Remote];
        var configuration = new PluginConfiguration { Rules = [rule] };
        var libraryManager = _library.LibraryManager();

        // The shared fake answers container queries with collections, which is what the tag rule needs here.
        using var services = new ServiceCollection()
            .AddSingleton(libraryManager)
            .AddSingleton(_library.LinkedChildren())
            .AddSingleton<IDbContextFactory<JellyfinDbContext>>(_database)
            .BuildServiceProvider();
        using var index = new RestrictionIndex(services, NullLogger<RestrictionIndex>.Instance, () => configuration);

        return index.SnapshotFor(NetworkZone.Remote, null, UnknownUser.AllRules);
    }

    private sealed class Database : IDbContextFactory<JellyfinDbContext>, IDisposable
    {
        // Rows are inserted without the items they belong to.
        private readonly SqliteConnection _connection = new("Data Source=:memory:;Foreign Keys=False");

        public Database()
        {
            _connection.Open();
            using var context = CreateDbContext();
            context.Database.EnsureCreated();
        }

        public JellyfinDbContext CreateDbContext()
            => new(
                new DbContextOptionsBuilder<JellyfinDbContext>().UseSqlite(_connection).Options,
                NullLogger<JellyfinDbContext>.Instance,
                Substitute.For<IJellyfinDatabaseProvider>(),
                new NoLockBehavior(NullLogger<NoLockBehavior>.Instance));

        public void Add(Action<JellyfinDbContext> rows)
        {
            using var context = CreateDbContext();
            rows(context);
            context.SaveChanges();
        }

        public void Dispose() => _connection.Dispose();
    }
}
