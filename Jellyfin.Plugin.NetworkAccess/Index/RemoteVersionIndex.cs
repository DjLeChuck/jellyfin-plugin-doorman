using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Jellyfin.Data.Enums;
using Jellyfin.Plugin.NetworkAccess.Diagnostics;
using Jellyfin.Plugin.NetworkAccess.Configuration;
using MediaBrowser.Controller.Dto;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.NetworkAccess.Index;

public sealed class RemoteVersionIndex : IDisposable
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<RemoteVersionIndex> _logger;
    private readonly Lock _buildLock = new();
    private readonly Timer _debounceTimer;
    private volatile IndexSnapshot? _snapshot;

    public RemoteVersionIndex(IServiceProvider serviceProvider, ILogger<RemoteVersionIndex> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
        _debounceTimer = new Timer(_ => SafeRebuild(), null, Timeout.Infinite, Timeout.Infinite);
    }

    // Fail closed: a remote request that arrives before the first build waits for it
    // instead of seeing an unrestricted catalog.
    public IndexSnapshot Current => _snapshot ?? Rebuild();

    public bool IsBuilt => _snapshot is not null;

    public void ScheduleRebuild()
    {
        var delay = TimeSpan.FromSeconds(Math.Max(1, Plugin.CurrentConfiguration.RebuildDebounceSeconds));
        _debounceTimer.Change(delay, Timeout.InfiniteTimeSpan);
    }

    public IndexSnapshot Rebuild()
    {
        lock (_buildLock)
        {
            var stopwatch = Stopwatch.StartNew();
            var snapshot = Build(Plugin.CurrentConfiguration);
            _snapshot = snapshot;

            Log.IndexBuilt(_logger, stopwatch.ElapsedMilliseconds, snapshot.VideoCount, snapshot.BlockedVersionIds.Count, snapshot.HiddenItemIds.Count, snapshot.SqlExcludedIds.Length);

            return snapshot;
        }
    }

    public void Dispose() => _debounceTimer.Dispose();

    // A dimension of 0 means unknown (not probed yet): the version stays allowed.
    internal static bool IsBlocked(BaseItem video, PluginConfiguration configuration)
        => (video.Width > 0 && video.Width >= configuration.BlockFromWidth)
           || (video.Height > 0 && video.Height >= configuration.BlockFromHeight);

    internal static IndexSnapshot Compute(
        IReadOnlyCollection<Video> videos,
        IReadOnlyDictionary<Guid, IReadOnlyList<Guid>> collections,
        PluginConfiguration configuration)
    {
        var blocked = new HashSet<Guid>();
        var hidden = new HashSet<Guid>();
        var sql = new HashSet<Guid>();

        foreach (var group in videos.GroupBy(v => v.PrimaryVersionId ?? v.Id))
        {
            var members = group.ToList();
            var blockedCount = 0;
            foreach (var member in members.Where(m => IsBlocked(m, configuration)))
            {
                blocked.Add(member.Id);
                blockedCount++;
            }

            // An item is hidden only when every one of its versions is blocked: a movie with a 1080p and a
            // 4K version stays visible, with its 1080p version only.
            if (blockedCount != members.Count)
            {
                continue;
            }

            hidden.Add(group.Key);
            hidden.UnionWith(members.Select(m => m.Id));
            sql.Add(group.Key);

            // Keep the SQL list short: the core already hides alternates behind their primary when both sit in
            // the same library. Alternates stored in another folder than their primary must be listed.
            var primary = members.Find(m => m.Id == group.Key);
            foreach (var alternate in members.Where(m => m.Id != group.Key))
            {
                if (primary is null || alternate.ParentId != primary.ParentId)
                {
                    sql.Add(alternate.Id);
                }
            }
        }

        if (configuration.HideEmptyParents)
        {
            // Seasons and series have no resolution of their own: they disappear once every episode is hidden.
            var episodes = videos.OfType<Episode>().Where(e => e.PrimaryVersionId is null).ToList();
            HideEmptyParents(episodes, e => e.SeasonId, hidden, sql);
            HideEmptyParents(episodes, e => e.SeriesId, hidden, sql);

            // Same for collections: hidden once all their linked children are.
            foreach (var (collectionId, children) in collections)
            {
                if (children.Count > 0 && children.All(hidden.Contains))
                {
                    hidden.Add(collectionId);
                    sql.Add(collectionId);
                }
            }
        }

        return new IndexSnapshot(blocked, hidden, sql, videos.Count);
    }

    private static void HideEmptyParents(List<Episode> episodes, Func<Episode, Guid> parentId, HashSet<Guid> hidden, HashSet<Guid> sql)
    {
        foreach (var group in episodes.Where(e => parentId(e) != Guid.Empty).GroupBy(parentId))
        {
            if (group.All(e => hidden.Contains(e.Id)))
            {
                hidden.Add(group.Key);
                sql.Add(group.Key);
            }
        }
    }

    private IndexSnapshot Build(PluginConfiguration configuration)
    {
        // Resolved on demand: injecting ILibraryManager would create a cycle
        // (IItemRepository decorator -> index -> ILibraryManager -> IItemRepository).
        // These queries carry no User, so the decorators let them through unfiltered.
        var libraryManager = _serviceProvider.GetRequiredService<ILibraryManager>();
        var videos = libraryManager.GetItemList(new InternalItemsQuery
        {
            MediaTypes = [MediaType.Video],
            IsFolder = false,
            IsVirtualItem = false,
            Recursive = true,
            // Versions merged by hand (MergeVersions) carry a PrimaryVersionId.
            IncludeAlternateVersions = true,
            // Local versions ("Movie - 1080p.mkv" next to "Movie - 2160p.mkv") are linked to their primary through
            // OwnerId and dropped from general queries unless this is set. Without it the index only sees the 4K
            // primary and hides a movie that also has a 1080p version.
            IncludeOwnedItems = true,
            // Defaults to true: the core would return one row per presentation key. Every version needs its own
            // row here, as in the core's own queries that want all versions.
            GroupByPresentationUniqueKey = false,
            DtoOptions = new DtoOptions(false),
        }).OfType<Video>().ToList();

        var collections = new Dictionary<Guid, IReadOnlyList<Guid>>();
        if (configuration.HideEmptyParents)
        {
            // A movie does not know its collection: the link lives in LinkedChildren, one query per collection.
            var linkedChildren = _serviceProvider.GetRequiredService<ILinkedChildrenService>();
            var boxSets = libraryManager.GetItemList(new InternalItemsQuery
            {
                IncludeItemTypes = [BaseItemKind.BoxSet],
                Recursive = true,
                DtoOptions = new DtoOptions(false),
            });

            foreach (var boxSet in boxSets)
            {
                collections[boxSet.Id] = linkedChildren.GetLinkedChildrenIds(boxSet.Id);
            }
        }

        return Compute(videos, collections, configuration);
    }

    private void SafeRebuild()
    {
        try
        {
            Rebuild();
        }
#pragma warning disable CA1031
        // A failed rebuild keeps the previous snapshot and must not take the timer thread down.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Log.IndexRebuildFailed(_logger, ex);
        }
    }
}
