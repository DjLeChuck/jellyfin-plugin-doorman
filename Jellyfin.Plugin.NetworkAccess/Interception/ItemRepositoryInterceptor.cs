using System;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Jellyfin.Plugin.NetworkAccess.Index;
using Jellyfin.Plugin.NetworkAccess.Infrastructure;
using Jellyfin.Plugin.NetworkAccess.Policy;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Persistence;

namespace Jellyfin.Plugin.NetworkAccess.Interception;

public class ItemRepositoryInterceptor : InterceptingProxy<IItemRepository>
{
    private static readonly ConditionalWeakTable<InternalItemsQuery, object> _applied = [];
    private static readonly object _marker = new();

    private AccessPolicy _policy = null!;

    public static IItemRepository Wrap(IItemRepository inner, AccessPolicy policy)
        => InterceptingProxy.Create<IItemRepository, ItemRepositoryInterceptor>(inner, p =>
        {
            p._policy = policy;
        });

    internal static void Restrict(InternalItemsQuery query, IndexSnapshot snapshot)
    {
        // The same query object goes through several repository methods: apply the exclusion once.
        if (snapshot.SqlExcludedIds.Length == 0 || _applied.TryGetValue(query, out _))
        {
            return;
        }

        query.ExcludeItemIds = query.ExcludeItemIds.Length == 0
            ? snapshot.SqlExcludedIds
            : query.ExcludeItemIds.Union(snapshot.SqlExcludedIds).ToArray();

        _applied.AddOrUpdate(query, _marker);
    }

    protected override object? Intercept(MethodInfo method, object?[] args)
    {
        ArgumentNullException.ThrowIfNull(args);

        foreach (var arg in args)
        {
            // Only queries made on behalf of a user are restricted. Scans, scheduled tasks and the index build
            // have no User and must see everything. The HTTP context alone is not enough: it flows into
            // Task.Run calls started from a request.
            if (arg is InternalItemsQuery { User: not null } query)
            {
                Restrict(query, _policy.Current(query.User.Id));
            }
        }

        return Forward(method, args);
    }
}
