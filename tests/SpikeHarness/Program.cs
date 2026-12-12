using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Database.Implementations;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Plugin.NetworkAccess.Configuration;
using Jellyfin.Plugin.NetworkAccess.Filters;
using Jellyfin.Plugin.NetworkAccess.Index;
using Jellyfin.Plugin.NetworkAccess.Infrastructure;
using Jellyfin.Plugin.NetworkAccess.Interception;
using Jellyfin.Plugin.NetworkAccess.Zones;
using MediaBrowser.Common.Extensions;
using MediaBrowser.Common.Net;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Persistence;
using MediaBrowser.Model.Dto;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

// Harness code: the strict analyzers are meant for the plugin.
#pragma warning disable CS0067, CA1062, CA1812, CA1852, CA2007, CA1031, CA1303, CA1515, CA1822, CA1859

var failures = 0;
void Check(string name, bool ok)
{
    Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {name}");
    if (!ok) failures++;
}

var cfg = new PluginConfiguration();
Guid G() => Guid.NewGuid();

var uhdOnly = new Video { Id = G(), Width = 3840, Height = 2160 };
var scope4K = new Video { Id = G(), Width = 3840, Height = 1600 };
var hdOnly = new Video { Id = G(), Width = 1920, Height = 1080 };
var unknown = new Video { Id = G(), Width = 0, Height = 0 };
var folderA = G(); var folderB = G();
var mergedPrimary4K = new Video { Id = G(), Width = 3840, Height = 2160, ParentId = folderA };
var mergedAlt1080 = new Video { Id = G(), Width = 1920, Height = 1080, PrimaryVersionId = mergedPrimary4K.Id, ParentId = folderA };
var localPair4K = new Video { Id = G(), Width = 3840, Height = 2160, ParentId = folderA };
var localPairAlt4K = new Video { Id = G(), Width = 4096, Height = 1716, PrimaryVersionId = localPair4K.Id, OwnerId = localPair4K.Id, ParentId = folderA };
var localMixed4K = new Video { Id = G(), Width = 3840, Height = 2160, ParentId = folderA };
var localMixedAlt1080 = new Video { Id = G(), Width = 1920, Height = 1080, PrimaryVersionId = localMixed4K.Id, OwnerId = localMixed4K.Id, ParentId = folderA };
var crossLibPrimary = new Video { Id = G(), Width = 3840, Height = 2160, ParentId = folderA };
var crossLibAlt = new Video { Id = G(), Width = 3840, Height = 2160, PrimaryVersionId = crossLibPrimary.Id, ParentId = folderB };
var series4K = G(); var season4K = G();
var ep1 = new Episode { Id = G(), Width = 3840, Height = 2160, SeriesId = series4K, SeasonId = season4K };
var ep2 = new Episode { Id = G(), Width = 3840, Height = 2160, SeriesId = series4K, SeasonId = season4K };
var seriesMixed = G(); var seasonMixed = G();
var ep3 = new Episode { Id = G(), Width = 3840, Height = 2160, SeriesId = seriesMixed, SeasonId = seasonMixed };
var ep4 = new Episode { Id = G(), Width = 1280, Height = 720, SeriesId = seriesMixed, SeasonId = seasonMixed };

var videos = new List<Video> { uhdOnly, scope4K, hdOnly, unknown, mergedPrimary4K, mergedAlt1080, localPair4K, localPairAlt4K, localMixed4K, localMixedAlt1080, crossLibPrimary, crossLibAlt, ep1, ep2, ep3, ep4 };
var collection4K = G(); var collectionMixed = G(); var collectionEmpty = G(); var collectionWithSeries = G();
var collections = new Dictionary<Guid, IReadOnlyList<Guid>>
{
    [collection4K] = [uhdOnly.Id, scope4K.Id],
    [collectionMixed] = [uhdOnly.Id, hdOnly.Id],
    [collectionEmpty] = [],
    [collectionWithSeries] = [series4K, scope4K.Id],
};
var snapshot = RemoteVersionIndex.Compute(videos, collections, cfg);

Check("index: 4K-only movie hidden", snapshot.HiddenItemIds.Contains(uhdOnly.Id));
Check("index: 3840x1600 counted as 4K", snapshot.HiddenItemIds.Contains(scope4K.Id));
Check("index: 1080p movie visible", !snapshot.HiddenItemIds.Contains(hdOnly.Id) && !snapshot.BlockedVersionIds.Contains(hdOnly.Id));
Check("index: unknown dimensions allowed", !snapshot.HiddenItemIds.Contains(unknown.Id));
Check("index: 4K+1080p movie visible", !snapshot.HiddenItemIds.Contains(mergedPrimary4K.Id) && !snapshot.HiddenItemIds.Contains(mergedAlt1080.Id));
Check("index: local 1080p version (OwnerId) under a 4K primary: movie visible", !snapshot.HiddenItemIds.Contains(localMixed4K.Id) && snapshot.BlockedVersionIds.Contains(localMixed4K.Id) && !snapshot.BlockedVersionIds.Contains(localMixedAlt1080.Id));
Check("index: its 4K version blocked, not the 1080p", snapshot.BlockedVersionIds.Contains(mergedPrimary4K.Id) && !snapshot.BlockedVersionIds.Contains(mergedAlt1080.Id));
Check("index: all-4K series and season hidden", snapshot.HiddenItemIds.Contains(series4K) && snapshot.HiddenItemIds.Contains(season4K));
Check("index: mixed series visible, 4K episode hidden", !snapshot.HiddenItemIds.Contains(seriesMixed) && !snapshot.HiddenItemIds.Contains(seasonMixed) && snapshot.HiddenItemIds.Contains(ep3.Id));
Check("index: N-format source ids recognized", snapshot.IsBlockedVersion(mergedPrimary4K.Id.ToString("N")));
Check("index: all-4K collection hidden", snapshot.HiddenItemIds.Contains(collection4K) && snapshot.SqlExcludedIds.Contains(collection4K));
Check("index: mixed collection visible", !snapshot.HiddenItemIds.Contains(collectionMixed));
Check("index: empty collection left to the core", !snapshot.HiddenItemIds.Contains(collectionEmpty));
Check("index: collection of 4K series hidden", snapshot.HiddenItemIds.Contains(collectionWithSeries));
Check("SQL: alternate in the same folder left out of the SQL list (the core already excludes it)", snapshot.HiddenItemIds.Contains(localPairAlt4K.Id) && !snapshot.SqlExcludedIds.Contains(localPairAlt4K.Id) && snapshot.SqlExcludedIds.Contains(localPair4K.Id));
Check("SQL: alternate in another folder included in the SQL list", snapshot.SqlExcludedIds.Contains(crossLibAlt.Id));
Check("SQL: hidden parents included in the SQL list", snapshot.SqlExcludedIds.Contains(series4K) && snapshot.SqlExcludedIds.Contains(season4K));

var index = new FixedIndex(videos, collections);
var remote = new FakeZone(true);
var local = new FakeZone(false);
var user = new User();

var repo = new FakeRepository();
var remoteRepo = ItemRepositoryInterceptor.Wrap(repo, remote, index.Index);
var q1 = new InternalItemsQuery { User = user };
remoteRepo.GetItemList(q1);
Check("repo: remote user query gets the SQL exclusion list", snapshot.SqlExcludedIds.All(id => repo.LastQuery!.ExcludeItemIds.Contains(id)) && repo.LastQuery!.ExcludeItemIds.Length == snapshot.SqlExcludedIds.Length);
var q2 = new InternalItemsQuery { User = user, ExcludeItemIds = [hdOnly.Id] };
remoteRepo.GetItemIdsList(q2);
remoteRepo.GetItemIdsList(q2);
Check("repo: existing exclusions kept, without duplicates", q2.ExcludeItemIds.Contains(hdOnly.Id) && q2.ExcludeItemIds.Length == snapshot.SqlExcludedIds.Length + 1);
var q3 = new InternalItemsQuery();
remoteRepo.GetItemList(q3);
Check("repo: query without a user (scan, index) untouched", q3.ExcludeItemIds.Length == 0);
var q4 = new InternalItemsQuery { User = user };
ItemRepositoryInterceptor.Wrap(repo, local, index.Index).GetItemList(q4);
Check("repo: local query untouched", q4.ExcludeItemIds.Length == 0);
try
{
    repo.Throw = true;
    remoteRepo.GetItemList(new InternalItemsQuery());
    Check("proxy: original exception propagated", false);
}
catch (InvalidOperationException ex)
{
    Check("proxy: original exception propagated", ex.Message == "boom");
}
finally
{
    repo.Throw = false;
}

var all = new[] { uhdOnly, hdOnly, ep1, ep4 }.Select(v => new BaseItemEntity { Id = v.Id }).ToList();
var helpers = ItemQueryHelpersInterceptor.Wrap(new FakeHelpers(all), remote, index.Index);
var filtered = helpers.ApplyAccessFiltering(new JellyfinDbContext(), all.AsQueryable(), new InternalItemsQuery { User = user }).Select(e => e.Id).ToList();
Check("helpers: ApplyAccessFiltering filtered (NextUp, counts)", filtered.SequenceEqual(new[] { hdOnly.Id, ep4.Id }));
var leaf = helpers.GetAccessFilteredLeafItemsQuery(new JellyfinDbContext(), user).Count();
Check("helpers: GetAccessFilteredLeafItemsQuery filtered (User parameter)", leaf == 2);
var ordered = helpers.ApplyOrder(all.AsQueryable(), new InternalItemsQuery { User = user }, new JellyfinDbContext()).Count();
Check("helpers: ApplyOrder left alone", ordered == 4);
var once = helpers.ApplyAccessFiltering(new JellyfinDbContext(), all.AsQueryable(), new InternalItemsQuery { User = user });
var twice = helpers.ApplyAccessFiltering(new JellyfinDbContext(), once.Where(e => e.Id != Guid.Empty), new InternalItemsQuery { User = user });
Check("helpers: predicate not added twice in a chain", CountWhere(twice.Expression) == CountWhere(once.Expression) + 1);
var smallSql = ItemQueryHelpersInterceptor.Restrict(all.AsQueryable(), snapshot).Expression.ToString();
Check("helpers: small list -> plain Contains (multiple parameters)", !smallSql.Contains("Parameter", StringComparison.Ordinal));
var big = new IndexSnapshot([], [], Enumerable.Range(0, 1000).Select(_ => Guid.NewGuid()), 0);
var bigSql = ItemQueryHelpersInterceptor.Restrict(all.AsQueryable(), big).Expression.ToString();
Check("helpers: large list -> EF.Parameter (single JSON parameter)", bigSql.Contains("Parameter", StringComparison.Ordinal));
var noUser = helpers.ApplyAccessFiltering(new JellyfinDbContext(), all.AsQueryable(), new InternalItemsQuery()).Count();
Check("helpers: no user, not filtered", noUser == 4);

var sources = new FakeMediaSources(new List<MediaSourceInfo>
{
    new() { Id = mergedPrimary4K.Id.ToString("N") },
    new() { Id = mergedAlt1080.Id.ToString("N") },
});
var remoteSources = MediaSourceManagerInterceptor.Wrap(sources, remote, index.Index);
var staticList = remoteSources.GetStaticMediaSources(mergedPrimary4K, true);
Check("sources: static sources without the 4K", staticList.Count == 1 && staticList[0].Id == mergedAlt1080.Id.ToString("N"));
var playback = await remoteSources.GetPlaybackMediaSources(mergedPrimary4K, user, false, false, CancellationToken.None);
Check("sources: PlaybackInfo without the 4K", playback.Count == 1);
var localList = MediaSourceManagerInterceptor.Wrap(sources, local, index.Index).GetStaticMediaSources(mergedPrimary4K, true);
Check("sources: on the LAN, everything stays", localList.Count == 2);
try
{
    await remoteSources.GetMediaSource(mergedPrimary4K, mergedPrimary4K.Id.ToString("N"), null!, false, CancellationToken.None);
    Check("sources: blocked GetMediaSource -> ResourceNotFound", false);
}
catch (ResourceNotFoundException)
{
    Check("sources: blocked GetMediaSource -> ResourceNotFound", true);
}

var allowed = await remoteSources.GetMediaSource(mergedPrimary4K, mergedAlt1080.Id.ToString("N"), null!, false, CancellationToken.None);
Check("sources: allowed GetMediaSource forwarded", allowed.Id == mergedAlt1080.Id.ToString("N"));

string? Deny(string path, (string Key, string Value)[] route, string? query = null)
{
    var http = new DefaultHttpContext();
    http.Request.Path = path;
    if (query is not null)
    {
        http.Request.QueryString = new QueryString(query);
    }

    var routeData = new RouteData();
    foreach (var (k, v) in route)
    {
        routeData.Values[k] = v;
    }

    var ctx = new ResourceExecutingContext(new ActionContext(http, routeData, new ActionDescriptor()), new List<IFilterMetadata>(), new List<IValueProviderFactory>());
    return RemoteAccessGuardFilter.GetDenyReason(ctx, snapshot);
}

Check("guard: hidden /Items/{id} -> 404", Deny($"/Items/{uhdOnly.Id}", [("itemId", uhdOnly.Id.ToString())]) is not null);
Check("guard: item page of a mixed movie's 4K primary allowed", Deny($"/Items/{mergedPrimary4K.Id}", [("itemId", mergedPrimary4K.Id.ToString())]) is null);
Check("guard: stream without mediaSourceId allowed (the 1080p source will be picked)", Deny($"/Videos/{mergedPrimary4K.Id}/stream", [("itemId", mergedPrimary4K.Id.ToString())]) is null);
Check("guard: stream with 4K mediaSourceId -> 404", Deny($"/Videos/{mergedPrimary4K.Id}/stream", [("itemId", mergedPrimary4K.Id.ToString())], $"?mediaSourceId={mergedPrimary4K.Id:N}") is not null);
Check("guard: stream with 1080p mediaSourceId allowed", Deny($"/Videos/{mergedPrimary4K.Id}/stream", [("itemId", mergedPrimary4K.Id.ToString())], $"?MediaSourceId={mergedAlt1080.Id:N}") is null);
Check("guard: /Download of the 4K version -> 404", Deny($"/Items/{mergedPrimary4K.Id}/Download", [("itemId", mergedPrimary4K.Id.ToString())]) is not null);
Check("guard: /Download of the 1080p version allowed", Deny($"/Items/{mergedAlt1080.Id}/Download", [("itemId", mergedAlt1080.Id.ToString())]) is null);
Check("guard: subtitles of a 4K source (routeMediaSourceId) -> 404", Deny("/Videos/x/y/Subtitles/0/Stream.srt", [("routeItemId", mergedPrimary4K.Id.ToString()), ("routeMediaSourceId", mergedPrimary4K.Id.ToString("N"))]) is not null);

var services = new ServiceCollection();
services.AddLogging();
services.AddHttpContextAccessor();
services.AddSingleton<INetworkManager, FakeNetworkManager>();
services.AddSingleton<FakeRepository>();
services.AddSingleton<IItemRepository>(sp => sp.GetRequiredService<FakeRepository>());
services.AddSingleton<IMediaSourceManager, FakeMediaSourcesNeedingLibrary>();
services.AddSingleton<ILibraryManager, FakeLibraryManager>();
services.AddSingleton<ILinkedChildrenService>(new FakeLinkedChildren([]));
services.AddSingleton<NetworkZoneResolver>();
services.AddSingleton<RemoteVersionIndex>();
Check("DI: IItemRepository decorated", services.TryDecorate<IItemRepository>((sp, inner) => ItemRepositoryInterceptor.Wrap(inner, sp.GetRequiredService<NetworkZoneResolver>(), sp.GetRequiredService<RemoteVersionIndex>())));
Check("DI: IMediaSourceManager (registered by type) decorated", services.TryDecorate<IMediaSourceManager>((sp, inner) => MediaSourceManagerInterceptor.Wrap(inner, sp.GetRequiredService<NetworkZoneResolver>(), sp.GetRequiredService<RemoteVersionIndex>())));
Check("DI: missing service reported", !services.TryDecorate<IItemQueryHelpers>((sp, inner) => inner));
using (var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true }))
{
    Check("DI: resolution without a cycle", provider.GetRequiredService<ILibraryManager>() is FakeLibraryManager);
    Check("DI: proxies resolved", provider.GetRequiredService<IItemRepository>() is ItemRepositoryInterceptor && provider.GetRequiredService<IMediaSourceManager>() is MediaSourceManagerInterceptor);
    Check("DI: index built through ILibraryManager resolved on demand", provider.GetRequiredService<RemoteVersionIndex>().Rebuild().VideoCount == 1);
}

Check("ABI: intercepted methods present", InterceptingProxy.FindMissingMethods<IItemQueryHelpers>([.. ItemQueryHelpersInterceptor.FilteredMethods]).Length == 0);

if (args.Contains("--bench"))
{
    Bench.Run();
}

Console.WriteLine(failures == 0 ? "\nALL PASSED" : $"\n{failures} FAILED");
return failures == 0 ? 0 : 1;

internal static class Bench
{
    public static void Run()
    {
        Console.WriteLine("\n== Index bench (pure computation, without loading Jellyfin)");
        var rnd = new Random(42);
        foreach (var (count, share4K) in new[] { (10_000, 0.2), (50_000, 0.2), (50_000, 0.5), (200_000, 0.3) })
        {
            var vids = new List<Video>(count);
            var series = Enumerable.Range(0, count / 200).Select(_ => Guid.NewGuid()).ToArray();
            for (var i = 0; i < count; i++)
            {
                var uhd = rnd.NextDouble() < share4K;
                Video v = i % 2 == 0
                    ? new Episode { SeriesId = series[rnd.Next(series.Length)], SeasonId = Guid.NewGuid() }
                    : new Video();
                v.Id = Guid.NewGuid();
                v.Width = uhd ? 3840 : 1920;
                v.Height = uhd ? 2160 : 1080;
                vids.Add(v);
            }

            var cols = Enumerable.Range(0, 300).ToDictionary(_ => Guid.NewGuid(), _ => (IReadOnlyList<Guid>)Enumerable.Range(0, 8).Select(__ => vids[rnd.Next(vids.Count)].Id).ToList());
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var snap = RemoteVersionIndex.Compute(vids, cols, new PluginConfiguration());
            sw.Stop();
            Console.WriteLine($"{count,8} videos, {share4K:P0} in 4K: {sw.ElapsedMilliseconds,5} ms, {snap.HiddenItemIds.Count,7} hidden, {snap.SqlExcludedIds.Length,7} ids SQL");
        }
    }
}

internal sealed class FixedIndex
{
    public FixedIndex(List<Video> videos, Dictionary<Guid, IReadOnlyList<Guid>> collections)
    {
        var services = new ServiceCollection()
            .AddSingleton<ILibraryManager>(new FakeLibraryManager(videos, collections.Keys))
            .AddSingleton<ILinkedChildrenService>(new FakeLinkedChildren(collections))
            .BuildServiceProvider();
        Index = new RemoteVersionIndex(services, NullLogger<RemoteVersionIndex>.Instance);
        Index.Rebuild();
    }

    public RemoteVersionIndex Index { get; }
}

internal sealed class FakeZone(bool restricted) : NetworkZoneResolver(new HttpContextAccessor(), new FakeNetworkManager())
{
    public override bool IsRestrictedRequest() => restricted;
}

internal sealed class FakeNetworkManager : INetworkManager
{
    public bool IsInLocalNetwork(string address) => true;

    public bool IsInLocalNetwork(IPAddress address) => true;
}

internal sealed class FakeLibraryManager : ILibraryManager
{
    private readonly List<Video> _videos;

    public FakeLibraryManager(IItemRepository repository) => _videos = [new Video { Id = Guid.NewGuid(), Width = 3840, Height = 2160 }];

    private readonly List<BaseItem> _boxSets = [];

    public FakeLibraryManager(List<Video> videos, IEnumerable<Guid> boxSetIds)
    {
        _videos = videos;
        _boxSets = boxSetIds.Select(id => (BaseItem)new BoxSet { Id = id }).ToList();
    }

    public event EventHandler<ItemChangeEventArgs>? ItemAdded;

    public event EventHandler<ItemChangeEventArgs>? ItemUpdated;

    public event EventHandler<ItemChangeEventArgs>? ItemRemoved;

    public IReadOnlyList<BaseItem> GetItemList(InternalItemsQuery query)
    {
        if (query.IncludeItemTypes.Contains(Jellyfin.Data.Enums.BaseItemKind.BoxSet))
        {
            return _boxSets;
        }

        var videos = query.IncludeOwnedItems ? _videos : _videos.Where(v => v.OwnerId is null).ToList();
        return query.GroupByPresentationUniqueKey
            ? videos.GroupBy(v => v.PrimaryVersionId ?? v.Id).Select(g => (BaseItem)g.First()).ToList()
            : videos;
    }
}

internal sealed class FakeLinkedChildren(Dictionary<Guid, IReadOnlyList<Guid>> map) : ILinkedChildrenService
{
    public IReadOnlyList<Guid> GetLinkedChildrenIds(Guid parentId, int? childType = null) => map.TryGetValue(parentId, out var c) ? c : [];
}

internal sealed class FakeRepository : IItemRepository
{
    public InternalItemsQuery? LastQuery { get; private set; }

    public bool Throw { get; set; }

    public IReadOnlyList<BaseItem> GetItemList(InternalItemsQuery filter)
    {
        if (Throw)
        {
            throw new InvalidOperationException("boom");
        }

        LastQuery = filter;
        return [];
    }

    public IReadOnlyList<Guid> GetItemIdsList(InternalItemsQuery filter)
    {
        LastQuery = filter;
        return [];
    }
}

internal sealed class FakeHelpers(List<BaseItemEntity> items) : IItemQueryHelpers
{
    public IQueryable<BaseItemEntity> TranslateQuery(IQueryable<BaseItemEntity> baseQuery, JellyfinDbContext context, InternalItemsQuery filter) => baseQuery;

    public IQueryable<BaseItemEntity> PrepareItemQuery(JellyfinDbContext context, InternalItemsQuery filter) => items.AsQueryable();

    public IQueryable<BaseItemEntity> ApplyAccessFiltering(JellyfinDbContext context, IQueryable<BaseItemEntity> baseQuery, InternalItemsQuery filter) => baseQuery;

    public IQueryable<BaseItemEntity> ApplyNavigations(IQueryable<BaseItemEntity> dbQuery, InternalItemsQuery filter) => dbQuery;

    public IQueryable<BaseItemEntity> ApplyOrder(IQueryable<BaseItemEntity> query, InternalItemsQuery filter, JellyfinDbContext context) => query;

    public IQueryable<BaseItemEntity> BuildAccessFilteredDescendantsQuery(JellyfinDbContext context, InternalItemsQuery filter, Guid ancestorId) => items.AsQueryable();

    public IQueryable<BaseItemEntity> GetAccessFilteredLeafItemsQuery(JellyfinDbContext context, User user, bool includeOwnedItems = false) => items.AsQueryable();

    public System.Linq.Expressions.Expression<Func<BaseItemEntity, bool>> BuildHasDescendantFilter(JellyfinDbContext context, IQueryable<BaseItemEntity> descendants) => _ => true;

    public BaseItem? DeserializeBaseItem(BaseItemEntity entity, bool skipDeserialization = false) => null;

    public void PrepareFilterQuery(InternalItemsQuery query)
    {
    }
}

internal class FakeMediaSources(List<MediaSourceInfo> list) : IMediaSourceManager
{
    public Task<IReadOnlyList<MediaSourceInfo>> GetPlaybackMediaSources(BaseItem item, User user, bool allowMediaProbe, bool enablePathSubstitution, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<MediaSourceInfo>>(list);

    public IReadOnlyList<MediaSourceInfo> GetStaticMediaSources(BaseItem item, bool enablePathSubstitution, User? user = null) => list;

    public Task<MediaSourceInfo> GetMediaSource(BaseItem item, string mediaSourceId, string liveStreamId, bool enablePathSubstitution, CancellationToken cancellationToken)
        => Task.FromResult(list.First(s => s.Id == mediaSourceId));
}

internal sealed class FakeMediaSourcesNeedingLibrary(ILibraryManager libraryManager) : FakeMediaSources([])
{
    public ILibraryManager LibraryManager { get; } = libraryManager;
}

internal static partial class Program
{
    internal static int CountWhere(System.Linq.Expressions.Expression e)
        => e is System.Linq.Expressions.MethodCallExpression m
            ? (m.Method.Name == "Where" ? 1 : 0) + m.Arguments.Sum(CountWhere)
            : 0;
}
