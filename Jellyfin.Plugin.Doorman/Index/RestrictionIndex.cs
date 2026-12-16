using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading;
using Jellyfin.Data.Enums;
using Jellyfin.Database.Implementations;
using Jellyfin.Plugin.Doorman.Configuration;
using Jellyfin.Plugin.Doorman.Diagnostics;
using Jellyfin.Plugin.Doorman.Policy;
using MediaBrowser.Controller.Dto;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Doorman.Index;

// One snapshot per profile, that is per set of rules applying together. Facts about the library are collected
// once; snapshots are derived from them on demand.
public sealed class RestrictionIndex : IDisposable
{
    // Changes that never stop coming, as during a long scan, cannot postpone a rebuild beyond this many delays.
    private const int MaxDelayFactor = 4;
    private const int MaxDebounceSeconds = 3600;

    // A build that fails must not be tried again by every request.
    private static readonly TimeSpan _retryDelay = TimeSpan.FromSeconds(10);

    private static readonly BaseItemKind[] _containerKinds = [BaseItemKind.Series, BaseItemKind.Season, BaseItemKind.BoxSet, BaseItemKind.Folder];

    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<RestrictionIndex> _logger;
    private readonly Func<PluginConfiguration> _configuration;
    private readonly TimeProvider _time;
    private readonly Lock _buildLock = new();

    // Not the build lock: library events must not wait for a build in progress.
    private readonly Lock _scheduleLock = new();
    private readonly ITimer _rebuildTimer;
    private long? _pendingSince;
    private bool _immediate;
    private long _changes;
    private volatile IndexData? _data;
    private volatile BuildFailure? _failure;

    public RestrictionIndex(IServiceProvider serviceProvider, ILogger<RestrictionIndex> logger)
        : this(serviceProvider, logger, () => Plugin.CurrentConfiguration, TimeProvider.System)
    {
    }

    internal RestrictionIndex(IServiceProvider serviceProvider, ILogger<RestrictionIndex> logger, Func<PluginConfiguration> configuration, TimeProvider? time = null)
    {
        _configuration = configuration;
        _time = time ?? TimeProvider.System;
        _serviceProvider = serviceProvider;
        _logger = logger;
        _rebuildTimer = _time.CreateTimer(_ => OnRebuildDue(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    // Why the last build failed; null once one succeeds. With an earlier index, its rules stay in force.
    public string? LastError => _failure?.Error.Message;

    public IndexSnapshot SnapshotFor(string zone, Guid? userId, UnknownUser unknownUser)
    {
        // No need to wait for a build when no rule can apply.
        var current = _data?.Configuration ?? _configuration();
        if (!current.Rules.Any(r => r.Enabled && r.Zones.Contains(zone, StringComparer.OrdinalIgnoreCase)))
        {
            return IndexSnapshot.Empty;
        }

        // Fail closed: a request that arrives before the first build waits for it instead of seeing an
        // unrestricted catalog.
        var data = EnsureBuilt();
        var rules = data.Configuration.Rules;
        var profile = Enumerable.Range(0, rules.Length)
            .Where(i => RuleSelector.Applies(rules[i], zone, userId, unknownUser))
            .ToArray();
        if (profile.Length == 0)
        {
            return IndexSnapshot.Empty;
        }

        // The same instance for the same profile: the decorators recognize an exclusion list by reference.
        var key = string.Join(',', profile.Select(i => i.ToString(CultureInfo.InvariantCulture)));
        var snapshot = data.Snapshots.GetOrAdd(key, _ => new Lazy<IndexSnapshot>(() => ComputeProfile(data, profile)));
        try
        {
            return snapshot.Value;
        }
        catch (Exception ex)
        {
            // Lazy keeps the exception: drop it so that the next request computes the profile again.
            data.Snapshots.TryRemove(KeyValuePair.Create(key, snapshot));
            Log.ProfileFailed(_logger, ex);
            throw new IndexUnavailableException(ex);
        }
    }

    // Requests arriving together before the first build share it.
    internal IndexData EnsureBuilt()
    {
        if (_data is { } data)
        {
            return data;
        }

        lock (_buildLock)
        {
            if (_data is { } built)
            {
                return built;
            }

            if (_failure is { } failure && _time.GetElapsedTime(failure.At) < _retryDelay)
            {
                throw new IndexUnavailableException(failure.Error);
            }

            try
            {
                return Rebuild();
            }
            catch (Exception ex)
            {
                throw new IndexUnavailableException(ex);
            }
        }
    }

    // The index of the configuration in force, without waiting for the background rebuild of a change just saved.
    internal IndexData EnsureCurrent()
    {
        lock (_buildLock)
        {
            return _data is { } data && ReferenceEquals(data.Configuration, _configuration()) ? data : Rebuild();
        }
    }

    internal IndexData Rebuild()
    {
        lock (_buildLock)
        {
            long seen;
            lock (_scheduleLock)
            {
                seen = _changes;
            }

            var stopwatch = Stopwatch.StartNew();
            try
            {
                var configuration = _configuration();
                foreach (var problem in RuleSelector.Validate(configuration))
                {
                    Log.ConfigurationProblem(_logger, problem);
                }

                var data = Build(configuration);
                _data = data;
                _failure = null;
                CancelScheduledRebuild(seen);
                Log.IndexBuilt(_logger, stopwatch.ElapsedMilliseconds, data.Videos.Count);
                return data;
            }
            catch (Exception ex)
            {
                _failure = new BuildFailure(ex, _time.GetTimestamp());
                Log.IndexRebuildFailed(_logger, ex);
                throw;
            }
        }
    }

    public void ScheduleRebuild()
    {
        var delay = TimeSpan.FromSeconds(Math.Clamp(_configuration().RebuildDebounceSeconds, 1, MaxDebounceSeconds));
        lock (_scheduleLock)
        {
            _changes++;

            // The rebuild about to run will see this change: do not push it back.
            if (_immediate)
            {
                return;
            }

            _pendingSince ??= _time.GetTimestamp();
            var remaining = (delay * MaxDelayFactor) - _time.GetElapsedTime(_pendingSince.Value);
            var due = TimeSpan.FromTicks(Math.Clamp(remaining.Ticks, 0, delay.Ticks));
            _rebuildTimer.Change(due, Timeout.InfiniteTimeSpan);
        }
    }

    // A rule change must not wait for the debounce delay.
    public void RebuildSoon()
    {
        lock (_scheduleLock)
        {
            _changes++;
            _immediate = true;
            _rebuildTimer.Change(TimeSpan.Zero, Timeout.InfiniteTimeSpan);
        }
    }

    public void Dispose() => _rebuildTimer.Dispose();

    // A build has seen every change made before it started: the rebuild they scheduled, as a library scan does, would
    // only do the same work again.
    private void CancelScheduledRebuild(long seen)
    {
        lock (_scheduleLock)
        {
            if (_changes == seen)
            {
                _rebuildTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
                _pendingSince = null;
                _immediate = false;
            }
        }
    }

    // A dimension of 0 or a null range means unknown (not probed yet): the version stays allowed.
    internal static bool IsBlocked(VideoFacts video, IReadOnlyList<Target> targets)
        => targets.Any(t => t.Matches(video.Libraries, video.Tags)
            && (HidesTargets(t.Rule)
                || (t.Rule.MinWidth > 0 && video.Width >= t.Rule.MinWidth)
                || (t.Rule.MinHeight > 0 && video.Height >= t.Rule.MinHeight)
                || (video.Range is { } range && t.Rule.VideoRanges.Contains(range))));

    // A rule naming libraries or tags without any criterion on versions hides them whole.
    internal static bool HidesTargets(RestrictionRule rule)
        => (rule.Libraries.Length > 0 || rule.Tags.Length > 0) && !HasVersionCriterion(rule);

    // With tags, only the tagged part of a library goes: the library itself stays.
    internal static bool HidesLibraries(RestrictionRule rule)
        => rule.Tags.Length == 0 && HidesTargets(rule);

    internal static bool HasVersionCriterion(RestrictionRule rule)
        => rule.MinWidth > 0 || rule.MinHeight > 0 || rule.VideoRanges.Length > 0;

    internal static IndexSnapshot Compute(
        IReadOnlyCollection<VideoFacts> videos,
        IReadOnlyDictionary<Guid, IReadOnlyList<Guid>> collections,
        IReadOnlyList<RestrictionRule> rules,
        bool hideEmptyParents,
        IReadOnlyDictionary<Guid, IReadOnlyList<Guid>>? libraryFolders = null,
        IReadOnlyCollection<ContainerFacts>? containers = null)
    {
        var blocked = new HashSet<Guid>();
        var hidden = new HashSet<Guid>();
        var sql = new HashSet<Guid>();

        var targets = rules.Select(r => new Target(r, ItemTags.Clean(r.Tags))).ToArray();
        var groups = videos.GroupBy(v => v.PrimaryVersionId ?? v.Id).ToDictionary(g => g.Key, g => g.ToList());
        var groupTags = GroupTags(groups);

        foreach (var (key, members) in groups)
        {
            var blockedCount = 0;
            foreach (var member in members.Where(m => IsBlocked(m with { Tags = TagsOf(m, key, groupTags) }, targets)))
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

            hidden.Add(key);
            hidden.UnionWith(members.Select(m => m.Id));
            sql.Add(key);

            // Keep the SQL list short: the core already hides alternates behind their primary when both sit in
            // the same library. Alternates stored in another folder than their primary must be listed.
            var primary = members.Find(m => m.Id == key);
            foreach (var alternate in members.Where(m => m.Id != key))
            {
                if (primary is null || alternate.ParentId != primary.ParentId)
                {
                    sql.Add(alternate.Id);
                }
            }
        }

        if (hideEmptyParents)
        {
            // Seasons and series have no resolution of their own: they disappear once every episode is hidden.
            var episodes = videos.Where(e => e.IsEpisode && e.PrimaryVersionId is null).ToList();
            HideEmptyParents(episodes, e => e.SeasonId, hidden, sql);
            HideEmptyParents(episodes, e => e.SeriesId, hidden, sql);
        }

        // A tagged series or collection goes even when it holds nothing, and even when empty parents are kept.
        foreach (var target in targets.Where(t => t.Rule.Tags.Length > 0 && HidesTargets(t.Rule)))
        {
            foreach (var container in (containers ?? []).Where(c => target.Matches(c.Libraries, c.Tags)))
            {
                hidden.Add(container.Id);
                sql.Add(container.Id);
            }
        }

        // The library itself, and the folders behind it, are not videos: listed here so that they cannot be
        // opened either.
        foreach (var libraryId in rules.Where(HidesLibraries).SelectMany(r => r.Libraries))
        {
            if (libraryFolders is not null && libraryFolders.TryGetValue(libraryId, out var folders))
            {
                Guid[] ids = [libraryId, .. folders];
                hidden.UnionWith(ids);
                sql.UnionWith(ids);
            }
        }

        // Last, once everything else that hides a child is in.
        if (hideEmptyParents)
        {
            HideEmptyCollections(collections, hidden, sql);
        }

        return new IndexSnapshot(blocked, hidden, sql);
    }

    // Tags set on one version count for all of them: the core does not copy them to local versions.
    private static Dictionary<Guid, IReadOnlySet<string>> GroupTags(Dictionary<Guid, List<VideoFacts>> groups)
        => groups.Where(g => g.Value.Any(v => v.Tags.Count > 0))
            .ToDictionary(g => g.Key, g => (IReadOnlySet<string>)g.Value.SelectMany(v => v.Tags).ToHashSet(StringComparer.Ordinal));

    // An extra also gets the tags of the versions of its movie.
    private static IReadOnlySet<string> TagsOf(VideoFacts video, Guid key, Dictionary<Guid, IReadOnlySet<string>> groupTags)
    {
        var tags = groupTags.GetValueOrDefault(key) ?? video.Tags;
        return groupTags.TryGetValue(video.OwnerId, out var owner) ? tags.Union(owner).ToHashSet(StringComparer.Ordinal) : tags;
    }

    private static void HideEmptyParents(List<VideoFacts> episodes, Func<VideoFacts, Guid> parentId, HashSet<Guid> hidden, HashSet<Guid> sql)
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

    // A collection is hidden once all its linked children are. It may itself be a child of another one, listed
    // before it: go on until nothing changes.
    private static void HideEmptyCollections(IReadOnlyDictionary<Guid, IReadOnlyList<Guid>> collections, HashSet<Guid> hidden, HashSet<Guid> sql)
    {
        bool changed;
        do
        {
            changed = false;
            foreach (var (collectionId, children) in collections)
            {
                if (children.Count > 0 && children.All(hidden.Contains) && hidden.Add(collectionId))
                {
                    sql.Add(collectionId);
                    changed = true;
                }
            }
        }
        while (changed);
    }

    private IndexSnapshot ComputeProfile(IndexData data, int[] profile)
    {
        var rules = profile.Select(i => data.Configuration.Rules[i]).ToArray();
        var snapshot = Compute(data.Videos, data.Collections, rules, data.Configuration.HideEmptyParents, data.LibraryFolders, data.Containers);
        if (_logger.IsEnabled(LogLevel.Information))
        {
            var names = string.Join(", ", rules.Select(r => r.Name));
            Log.ProfileBuilt(_logger, names, snapshot.BlockedVersionIds.Count, snapshot.HiddenItemIds.Count, snapshot.SqlExcludedIds.Length);
        }

        return snapshot;
    }

    private IndexData Build(PluginConfiguration configuration)
    {
        // Resolved on demand: injecting ILibraryManager would create a cycle
        // (IItemRepository decorator -> index -> ILibraryManager -> IItemRepository).
        // These queries carry no User, so the decorators let them through unfiltered.
        var libraryManager = _serviceProvider.GetRequiredService<ILibraryManager>();
        var (libraryFolders, itemLibraries) = BuildLibraries(libraryManager, configuration);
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
        }).OfType<Video>()
            .Select(VideoFacts.From)
            .Select(v => itemLibraries.TryGetValue(v.Id, out var libraries) ? v with { Libraries = libraries } : v)
            .ToList();

        if (configuration.Rules.Any(r => r.Enabled && r.VideoRanges.Length > 0))
        {
            var ranges = ReadVideoRanges();
            videos = videos.Select(v => ranges.TryGetValue(v.Id, out var range) ? v with { Range = range } : v).ToList();
        }

        var containers = new List<ContainerFacts>();
        var wanted = ItemTags.Clean(configuration.Rules.Where(r => r.Enabled).SelectMany(r => r.Tags));
        if (wanted.Length > 0)
        {
            var tags = ReadTags(wanted);
            videos = videos.Select(v => v with { Tags = TagsReaching(tags, v.Id, v.SeasonId, v.SeriesId, v.OwnerId) }).ToList();

            if (configuration.Rules.Any(r => r.Enabled && r.Tags.Length > 0 && HidesTargets(r)))
            {
                containers = libraryManager.GetItemList(new InternalItemsQuery
                {
                    IncludeItemTypes = _containerKinds,
                    Recursive = true,
                    DtoOptions = new DtoOptions(false),
                })
                    .Where(i => tags.ContainsKey(i.Id))
                    .Select(i => new ContainerFacts(i.Id, tags[i.Id], itemLibraries.GetValueOrDefault(i.Id) ?? []))
                    .ToList();
            }
        }

        var collections = new Dictionary<Guid, IReadOnlyList<Guid>>();
        if (configuration.HideEmptyParents)
        {
            var boxSets = libraryManager.GetItemIds(new InternalItemsQuery
            {
                IncludeItemTypes = [BaseItemKind.BoxSet],
                Recursive = true,
            });
            collections = ReadLinkedChildren(boxSets);
        }

        return new IndexData(videos, containers, collections, libraryFolders, configuration);
    }

    private static HashSet<string> TagsReaching(Dictionary<Guid, HashSet<string>> tags, params Guid[] ids)
        => ids.SelectMany(id => tags.GetValueOrDefault(id) ?? []).ToHashSet(StringComparer.Ordinal);

    private Dictionary<Guid, HashSet<string>> ReadTags(string[] wanted)
    {
        using var context = _serviceProvider.GetRequiredService<IDbContextFactory<JellyfinDbContext>>().CreateDbContext();
        return ItemTags.Read(context.ItemValuesMap.AsNoTracking(), context.AncestorIds.AsNoTracking(), wanted);
    }

    // A movie does not know its collection: the link lives in LinkedChildren. Read in one query, as ILinkedChildrenService
    // only answers for one collection at a time.
    private Dictionary<Guid, IReadOnlyList<Guid>> ReadLinkedChildren(IReadOnlyList<Guid> parentIds)
    {
        if (parentIds.Count == 0)
        {
            return [];
        }

        var ids = parentIds.ToArray();
        using var context = _serviceProvider.GetRequiredService<IDbContextFactory<JellyfinDbContext>>().CreateDbContext();
        return context.LinkedChildren.AsNoTracking()
            .Where(link => ids.Contains(link.ParentId))
            .Select(link => new { link.ParentId, link.ChildId })
            .AsEnumerable()
            .GroupBy(link => link.ParentId, link => link.ChildId)
            .ToDictionary(children => children.Key, children => (IReadOnlyList<Guid>)children.ToList());
    }

    private Dictionary<Guid, VideoRangeCategory> ReadVideoRanges()
    {
        using var context = _serviceProvider.GetRequiredService<IDbContextFactory<JellyfinDbContext>>().CreateDbContext();
        return VideoRanges.Read(context.MediaStreamInfos.AsNoTracking());
    }

    // For each library named by a rule: its physical folders, and the videos and containers they hold.
    private (Dictionary<Guid, IReadOnlyList<Guid>> Folders, Dictionary<Guid, List<Guid>> ItemLibraries) BuildLibraries(
        ILibraryManager libraryManager,
        PluginConfiguration configuration)
    {
        var folders = new Dictionary<Guid, IReadOnlyList<Guid>>();
        var itemLibraries = new Dictionary<Guid, List<Guid>>();
        var enabled = configuration.Rules.Where(r => r.Enabled).ToArray();
        var tagged = enabled.Where(r => r.Tags.Length > 0).SelectMany(r => r.Libraries).ToHashSet();
        foreach (var rule in enabled)
        {
            foreach (var libraryId in rule.Libraries.Where(id => !folders.ContainsKey(id)))
            {
                if (libraryManager.GetItemById(libraryId) is not CollectionFolder library)
                {
                    // A stale or mistyped id would silently leave the library open.
                    Log.ConfigurationProblem(_logger, $"rule '{rule.Name}': unknown library '{libraryId}'");
                    continue;
                }

                folders[libraryId] = library.PhysicalFolderIds;

                // An empty TopParentIds would not restrict the query at all.
                if (library.PhysicalFolderIds.Length == 0)
                {
                    continue;
                }

                var videoIds = libraryManager.GetItemIds(new InternalItemsQuery
                {
                    TopParentIds = library.PhysicalFolderIds,
                    MediaTypes = [MediaType.Video],
                    IsFolder = false,
                    Recursive = true,
                    // Same reasons as for the main query below: every version counts.
                    IncludeAlternateVersions = true,
                    IncludeOwnedItems = true,
                    GroupByPresentationUniqueKey = false,
                });

                // Only a rule with tags looks up the library of a container.
                IEnumerable<Guid> containerIds = !tagged.Contains(libraryId)
                    ? []
                    : libraryManager.GetItemIds(new InternalItemsQuery
                    {
                        TopParentIds = library.PhysicalFolderIds,
                        IncludeItemTypes = _containerKinds,
                        Recursive = true,
                    });

                foreach (var itemId in videoIds.Concat(containerIds))
                {
                    if (!itemLibraries.TryGetValue(itemId, out var libraries))
                    {
                        itemLibraries[itemId] = libraries = [];
                    }

                    if (!libraries.Contains(libraryId))
                    {
                        libraries.Add(libraryId);
                    }
                }
            }
        }

        return (folders, itemLibraries);
    }

    private void OnRebuildDue()
    {
        // Cleared before building: what changes during the build needs another one.
        lock (_scheduleLock)
        {
            _pendingSince = null;
            _immediate = false;
        }

        try
        {
            Rebuild();
        }
#pragma warning disable CA1031
        // Already logged. A failed rebuild keeps the previous snapshot and must not take the timer thread down.
        catch (Exception)
#pragma warning restore CA1031
        {
        }
    }
}

internal sealed record BuildFailure(Exception Error, long At);

// A rule with its tags cleaned once.
internal sealed record Target(RestrictionRule Rule, IReadOnlyList<string> Tags)
{
    // Libraries and tags narrow together; any of each is enough.
    public bool Matches(IReadOnlyList<Guid> libraries, IReadOnlySet<string> tags)
        => (Rule.Libraries.Length == 0 || Rule.Libraries.Any(libraries.Contains))
            && (Rule.Tags.Length == 0 || Tags.Any(tags.Contains));
}

internal sealed record IndexData(
    IReadOnlyList<VideoFacts> Videos,
    IReadOnlyList<ContainerFacts> Containers,
    IReadOnlyDictionary<Guid, IReadOnlyList<Guid>> Collections,
    IReadOnlyDictionary<Guid, IReadOnlyList<Guid>> LibraryFolders,
    PluginConfiguration Configuration)
{
    public ConcurrentDictionary<string, Lazy<IndexSnapshot>> Snapshots { get; } = new(StringComparer.Ordinal);
}
