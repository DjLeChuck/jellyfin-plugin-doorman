using System;
using System.Collections.Frozen;
using System.Linq;
using System.Reflection;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Plugin.NetworkAccess.Index;
using Jellyfin.Plugin.NetworkAccess.Infrastructure;
using Jellyfin.Plugin.NetworkAccess.Zones;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Jellyfin.Plugin.NetworkAccess.Interception;

public class ItemQueryHelpersInterceptor : InterceptingProxy<IItemQueryHelpers>
{
    // NextUp, item counts and similar items build their EF queries themselves and never go through
    // IItemRepository: the exclusion is applied to the IQueryable these helpers return.
    internal static readonly FrozenSet<string> FilteredMethods = new[]
    {
        nameof(IItemQueryHelpers.TranslateQuery),
        nameof(IItemQueryHelpers.PrepareItemQuery),
        nameof(IItemQueryHelpers.ApplyAccessFiltering),
        nameof(IItemQueryHelpers.BuildAccessFilteredDescendantsQuery),
        nameof(IItemQueryHelpers.GetAccessFilteredLeafItemsQuery),
    }.ToFrozenSet(StringComparer.Ordinal);

    // Up to this size a plain Contains is cheaper. Above it, EF.Parameter sends one JSON parameter
    // (json_each) instead of one SQL parameter per id.
    internal const int SingleParameterThreshold = 256;

    private NetworkZoneResolver _zone = null!;
    private RemoteVersionIndex _index = null!;

    public static IItemQueryHelpers Wrap(IItemQueryHelpers inner, NetworkZoneResolver zone, RemoteVersionIndex index)
        => InterceptingProxy.Create<IItemQueryHelpers, ItemQueryHelpersInterceptor>(inner, p =>
        {
            p._zone = zone;
            p._index = index;
        });

    internal static IQueryable<BaseItemEntity> Restrict(IQueryable<BaseItemEntity> query, IndexSnapshot snapshot)
    {
        var excluded = snapshot.SqlExcludedIds;
        // The helpers call each other: skip when the predicate is already in the chain, as repeating it
        // doubles the cost of the query.
        if (excluded.Length == 0 || ExpressionReferenceFinder.References(query.Expression, excluded))
        {
            return query;
        }

        return excluded.Length > SingleParameterThreshold
            ? query.Where(e => !EF.Parameter(excluded).Contains(e.Id))
            : query.Where(e => !excluded.Contains(e.Id));
    }

    protected override object? Intercept(MethodInfo method, object?[] args)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(args);

        var result = Forward(method, args);

        if (result is IQueryable<BaseItemEntity> query
            && FilteredMethods.Contains(method.Name)
            && IsUserScoped(args)
            && _zone.IsRestrictedRequest())
        {
            return Restrict(query, _index.Current);
        }

        return result;
    }

    private static bool IsUserScoped(object?[] args)
        => args.Any(a => a is InternalItemsQuery { User: not null } or User);
}
