using System;
using System.Threading.Tasks;
using Jellyfin.Plugin.NetworkAccess.Diagnostics;
using Jellyfin.Plugin.NetworkAccess.Index;
using Jellyfin.Plugin.NetworkAccess.Zones;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.NetworkAccess.Filters;

public class RemoteAccessGuardFilter : IAsyncResourceFilter
{
    private static readonly string[] _itemIdKeys = ["itemId", "routeItemId"];
    private static readonly string[] _mediaSourceIdKeys = ["mediaSourceId", "routeMediaSourceId"];

    private readonly NetworkZoneResolver _zone;
    private readonly RemoteVersionIndex _index;
    private readonly ILogger<RemoteAccessGuardFilter> _logger;

    public RemoteAccessGuardFilter(NetworkZoneResolver zone, RemoteVersionIndex index, ILogger<RemoteAccessGuardFilter> logger)
    {
        _zone = zone;
        _index = index;
        _logger = logger;
    }

    public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        if (_zone.IsRestrictedRequest())
        {
            var reason = GetDenyReason(context, _index.Current);
            if (reason is not null)
            {
                if (_logger.IsEnabled(LogLevel.Debug))
                {
                    Log.Denied(_logger, context.HttpContext.Request.Path.Value ?? string.Empty, reason);
                }

                // 404 rather than 403: do not confirm that the item exists.
                context.Result = new NotFoundResult();
                return;
            }
        }

        await next().ConfigureAwait(false);
    }

    internal static string? GetDenyReason(ResourceExecutingContext context, IndexSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(snapshot);

        var routeValues = context.RouteData.Values;
        var query = context.HttpContext.Request.Query;

        // Direct access by id (item page, images...) bypasses the catalog decorators.
        foreach (var key in _itemIdKeys)
        {
            var itemId = routeValues.TryGetValue(key, out var value) ? value?.ToString() : null;
            if (snapshot.IsHidden(itemId))
            {
                return "hidden item";
            }

            // /Download and /File serve item.Path directly, bypassing the media source decorator.
            if (IsFileRoute(context.HttpContext.Request.Path) && snapshot.IsBlockedVersion(itemId))
            {
                return "blocked version file";
            }
        }

        // The id of a blocked version can come from the route or from the query string.
        foreach (var key in _mediaSourceIdKeys)
        {
            var fromRoute = routeValues.TryGetValue(key, out var value) ? value?.ToString() : null;
            string? fromQuery = query.TryGetValue(key, out var values) ? values.ToString() : null;
            if (snapshot.IsBlockedVersion(fromRoute) || snapshot.IsBlockedVersion(fromQuery))
            {
                return "blocked media source";
            }
        }

        return null;
    }

    private static bool IsFileRoute(PathString path)
    {
        var value = path.Value ?? string.Empty;
        return value.EndsWith("/Download", StringComparison.OrdinalIgnoreCase)
               || value.EndsWith("/File", StringComparison.OrdinalIgnoreCase);
    }
}
