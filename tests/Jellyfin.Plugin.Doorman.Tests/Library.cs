using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Data.Enums;
using Jellyfin.Database.Implementations;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Plugin.Doorman.Configuration;
using Jellyfin.Plugin.Doorman.Index;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Jellyfin.Plugin.Doorman.Tests;

// A small library covering every shape the index has to handle, with the default rule applied.
internal sealed class Library
{
    private readonly Guid _folderA = Guid.NewGuid();
    private readonly Guid _folderB = Guid.NewGuid();

    public Library()
    {
        UhdOnly = Movie(3840, 2160);
        Scope4K = Movie(3840, 1600);
        HdOnly = Movie(1920, 1080);
        Unknown = Movie(0, 0);
        MergedPrimary4K = Movie(3840, 2160);
        MergedAlt1080 = Movie(1920, 1080, MergedPrimary4K);
        LocalPair4K = Movie(3840, 2160);
        LocalPairAlt4K = Movie(4096, 1716, LocalPair4K, owned: true);
        LocalMixed4K = Movie(3840, 2160);
        LocalMixedAlt1080 = Movie(1920, 1080, LocalMixed4K, owned: true);
        CrossLibraryPrimary = Movie(3840, 2160);
        CrossLibraryAlt = Movie(3840, 2160, CrossLibraryPrimary);
        CrossLibraryAlt.ParentId = _folderB;
        Episode1 = Episode(3840, 2160, Series4K, Season4K);
        Episode2 = Episode(3840, 2160, Series4K, Season4K);
        Episode3 = Episode(3840, 2160, SeriesMixed, SeasonMixed);
        Episode4 = Episode(1280, 720, SeriesMixed, SeasonMixed);

        Videos = [UhdOnly, Scope4K, HdOnly, Unknown, MergedPrimary4K, MergedAlt1080, LocalPair4K, LocalPairAlt4K, LocalMixed4K, LocalMixedAlt1080, CrossLibraryPrimary, CrossLibraryAlt, Episode1, Episode2, Episode3, Episode4];
        Collections = new Dictionary<Guid, IReadOnlyList<Guid>>
        {
            [Collection4K] = [UhdOnly.Id, Scope4K.Id],
            [CollectionMixed] = [UhdOnly.Id, HdOnly.Id],
            [CollectionEmpty] = [],
            [CollectionWithSeries] = [Series4K, Scope4K.Id],
        };
        Snapshot = RestrictionIndex.Compute(Videos.Select(VideoFacts.From).ToList(), Collections, new PluginConfiguration().Rules, hideEmptyParents: true);
    }

    public Video UhdOnly { get; }

    public Video Scope4K { get; }

    public Video HdOnly { get; }

    public Video Unknown { get; }

    public Video MergedPrimary4K { get; }

    public Video MergedAlt1080 { get; }

    public Video LocalPair4K { get; }

    public Video LocalPairAlt4K { get; }

    public Video LocalMixed4K { get; }

    public Video LocalMixedAlt1080 { get; }

    public Video CrossLibraryPrimary { get; }

    public Video CrossLibraryAlt { get; }

    public Video Episode1 { get; }

    public Video Episode2 { get; }

    public Video Episode3 { get; }

    public Video Episode4 { get; }

    public Guid Series4K { get; } = Guid.NewGuid();

    public Guid Season4K { get; } = Guid.NewGuid();

    public Guid SeriesMixed { get; } = Guid.NewGuid();

    public Guid SeasonMixed { get; } = Guid.NewGuid();

    public Guid Collection4K { get; } = Guid.NewGuid();

    public Guid CollectionMixed { get; } = Guid.NewGuid();

    public Guid CollectionEmpty { get; } = Guid.NewGuid();

    public Guid CollectionWithSeries { get; } = Guid.NewGuid();

    public IReadOnlyList<Video> Videos { get; }

    public IReadOnlyDictionary<Guid, IReadOnlyList<Guid>> Collections { get; }

    public IndexSnapshot Snapshot { get; }

    // Answers the two index queries, mimicking how the core drops owned and grouped versions.
    public ILibraryManager LibraryManager()
    {
        var libraryManager = Substitute.For<ILibraryManager>();
        libraryManager.GetItemList(Arg.Any<InternalItemsQuery>()).Returns(call =>
        {
            var query = call.Arg<InternalItemsQuery>();
            // BoxSets are the only containers this library holds as items.
            if (query.IncludeItemTypes.Length > 0)
            {
                return query.IncludeItemTypes.Contains(BaseItemKind.BoxSet)
                    ? Collections.Keys.Select(id => (BaseItem)new BoxSet { Id = id }).ToList()
                    : [];
            }

            if (!query.MediaTypes.Contains(MediaType.Video) || query.IsFolder != false)
            {
                return [];
            }

            var videos = Videos.Where(v => query.IncludeOwnedItems || v.OwnerId == Guid.Empty);
            return query.GroupByPresentationUniqueKey
                ? videos.GroupBy(v => v.PrimaryVersionId ?? v.Id).Select(g => (BaseItem)g.First()).ToList()
                : videos.Cast<BaseItem>().ToList();
        });
        libraryManager.GetItemIds(Arg.Is<InternalItemsQuery>(q => q.IncludeItemTypes.Length == 1 && q.IncludeItemTypes[0] == BaseItemKind.BoxSet))
            .Returns(Collections.Keys.ToList());
        return libraryManager;
    }

    // A database holding the content of the collections. Registered by factory, so that the provider disposes it.
    public Database Database()
    {
        var database = new Database();
        database.Add(context => context.LinkedChildren.AddRange(Collections.SelectMany(c => c.Value.Select((child, order) => new LinkedChildEntity
        {
            ParentId = c.Key,
            ChildId = child,
            SortOrder = order,
            ChildType = Jellyfin.Database.Implementations.Entities.LinkedChildType.Manual,
        }))));
        return database;
    }

    public RestrictionIndex Index(PluginConfiguration? configuration = null)
    {
        var services = new ServiceCollection()
            .AddSingleton(LibraryManager())
            .AddSingleton<IDbContextFactory<JellyfinDbContext>>(_ => Database())
            .BuildServiceProvider();
        return new RestrictionIndex(services, NullLogger<RestrictionIndex>.Instance, () => configuration ?? new PluginConfiguration());
    }

    private Video Movie(int width, int height, Video? primary = null, bool owned = false)
        => new()
        {
            Id = Guid.NewGuid(),
            Width = width,
            Height = height,
            ParentId = _folderA,
            PrimaryVersionId = primary?.Id,
            OwnerId = owned ? primary!.Id : Guid.Empty,
        };

    private static Episode Episode(int width, int height, Guid series, Guid season)
        => new() { Id = Guid.NewGuid(), Width = width, Height = height, SeriesId = series, SeasonId = season };
}
