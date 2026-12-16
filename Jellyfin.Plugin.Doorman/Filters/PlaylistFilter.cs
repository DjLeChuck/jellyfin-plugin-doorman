using System;
using System.Collections.Frozen;
using System.Linq;
using Jellyfin.Plugin.Doorman.Policy;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Querying;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Jellyfin.Plugin.Doorman.Filters;

// The content of a playlist is read item by item in memory: no query to restrict, so the answer is filtered. The action
// loads the whole playlist before paging, so it is asked for all of it and paged here: pages and totals stay right.
public class PlaylistFilter : IActionFilter
{
    // Jellyfin.Api is not referenced by plugins.
    internal const string ControllerTypeName = "Jellyfin.Api.Controllers.PlaylistsController, Jellyfin.Api";
    internal const string ItemsAction = "GetPlaylistItems";
    internal const string PlaylistAction = "GetPlaylist";

    internal static readonly string[] PagingArguments = ["startIndex", "limit"];

    private static readonly object _pageKey = new();

    private readonly AccessPolicy _policy;

    public PlaylistFilter(AccessPolicy policy)
    {
        _policy = policy;
    }

    public void OnActionExecuting(ActionExecutingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (ActionName(context) != ItemsAction)
        {
            return;
        }

        // As the repository does: the rules of the user the listing is made for.
        var userId = context.ActionArguments.TryGetValue("userId", out var value) && value is Guid id && id != Guid.Empty ? id : (Guid?)null;
        var hidden = _policy.Current(userId).HiddenItemIds;
        if (hidden.Count == 0)
        {
            return;
        }

        var arguments = context.ActionArguments;
        context.HttpContext.Items[_pageKey] = new Page(Argument(context, "startIndex"), Argument(context, "limit"), hidden);
        foreach (var name in PagingArguments)
        {
            arguments[name] = null;
        }
    }

    public void OnActionExecuted(ActionExecutedContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.Result is not ObjectResult result)
        {
            return;
        }

        if (result.Value is QueryResult<BaseItemDto> items && context.HttpContext.Items[_pageKey] is Page page)
        {
            var visible = items.Items.Where(i => !page.Hidden.Contains(i.Id)).ToList();
            items.TotalRecordCount = visible.Count;
            items.StartIndex = page.Start ?? 0;
            items.Items = visible.Skip(page.Start ?? 0).Take(page.Limit ?? visible.Count).ToList();
        }
        else if (result.Value is PlaylistDto playlist && ActionName(context) == PlaylistAction)
        {
            var hidden = _policy.Current().HiddenItemIds;
            playlist.ItemIds = playlist.ItemIds.Where(id => !hidden.Contains(id)).ToList();
        }
    }

    private static string? ActionName(FilterContext context)
        => context.ActionDescriptor is ControllerActionDescriptor { ControllerName: "Playlists" } action ? action.ActionName : null;

    private static int? Argument(ActionExecutingContext context, string name)
        => context.ActionArguments.TryGetValue(name, out var value) ? value as int? : null;

    private sealed record Page(int? Start, int? Limit, FrozenSet<Guid> Hidden);
}
