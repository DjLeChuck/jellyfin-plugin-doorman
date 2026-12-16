using System;
using System.Linq;
using System.Threading.Tasks;
using Jellyfin.Plugin.Doorman.Diagnostics;
using Jellyfin.Plugin.Doorman.Index;
using Jellyfin.Plugin.Doorman.Policy;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Doorman.Filters;

public class AccessGuardFilter : IAsyncResourceFilter
{
    // Jellyfin.Api is not referenced by plugins.
    internal const string FileControllerTypeName = "Jellyfin.Api.Controllers.LibraryController, Jellyfin.Api";

    internal static readonly string[] FileActions = ["GetDownload", "GetFile"];

    private static readonly string[] _itemIdKeys = ["itemId", "routeItemId"];
    private static readonly string[] _mediaSourceIdKeys = ["mediaSourceId", "routeMediaSourceId"];

    private readonly AccessPolicy _policy;
    private readonly ILogger<AccessGuardFilter> _logger;

    public AccessGuardFilter(AccessPolicy policy, ILogger<AccessGuardFilter> logger)
    {
        _policy = policy;
        _logger = logger;
    }

    public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        // Signing in, for one, names no item: it must not depend on the index.
        string? reason = null;
        if (NamesSomething(context))
        {
            var unknownUser = IsImageRoute(context.HttpContext.Request.Path) ? UnknownUser.RulesForEveryone : UnknownUser.AllRules;
            reason = GetDenyReason(context, _policy.Current(unknownUser: unknownUser));
        }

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
            if (IsFileAction(context.ActionDescriptor) && snapshot.IsBlockedVersion(itemId))
            {
                return "blocked version file";
            }
        }

        // Listing the content of a hidden item would still give away what the query does not exclude, such as
        // the genres of a hidden library.
        // Every value of a repeated parameter is checked: binding takes the first one, and their joined form parses
        // as no id at all.
        if (query["parentId"].Any(snapshot.IsHidden))
        {
            return "hidden parent";
        }

        // PlaybackInfo only takes the source as a wish: SourceFallbackFilter drops a blocked one.
        if (SourceFallbackFilter.IsPlaybackInfo(context.ActionDescriptor))
        {
            return null;
        }

        // The id of a blocked version can come from the route or from the query string.
        foreach (var key in _mediaSourceIdKeys)
        {
            var fromRoute = routeValues.TryGetValue(key, out var value) ? value?.ToString() : null;
            if (snapshot.IsBlockedVersion(fromRoute) || query[key].Any(snapshot.IsBlockedVersion))
            {
                return "blocked media source";
            }
        }

        return null;
    }

    internal static bool IsImageRoute(PathString path)
        => path.Value?.Contains("/Images/", StringComparison.OrdinalIgnoreCase) == true;

    private static bool NamesSomething(ResourceExecutingContext context)
    {
        var routeValues = context.RouteData.Values;
        var query = context.HttpContext.Request.Query;
        return _itemIdKeys.Concat(_mediaSourceIdKeys).Any(routeValues.ContainsKey)
            || _mediaSourceIdKeys.Append("parentId").Any(query.ContainsKey);
    }

    // By action rather than by path: routing also accepts a trailing slash, for one.
    private static bool IsFileAction(ActionDescriptor action)
        => action is ControllerActionDescriptor { ControllerName: "Library" } controller
            && FileActions.Contains(controller.ActionName);
}
