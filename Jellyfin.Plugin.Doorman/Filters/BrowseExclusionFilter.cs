using System;
using System.Linq;
using Jellyfin.Plugin.Doorman.Policy;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Jellyfin.Plugin.Doorman.Filters;

// Without recursive, the core reads the children of a folder, a collection or a season in memory, never through the
// repository. That path honours ExcludeItemIds, so paging and totals stay right.
public class BrowseExclusionFilter : IActionFilter
{
    // Jellyfin.Api is not referenced by plugins.
    internal const string ControllerTypeName = "Jellyfin.Api.Controllers.ItemsController, Jellyfin.Api";
    internal const string ExcludeArgument = "excludeItemIds";

    internal static readonly string[] Actions = ["GetItems", "GetItemsByUserIdLegacy"];

    private readonly AccessPolicy _policy;

    public BrowseExclusionFilter(AccessPolicy policy)
    {
        _policy = policy;
    }

    public void OnActionExecuting(ActionExecutingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.ActionDescriptor is not ControllerActionDescriptor { ControllerName: "Items" } action
            || !Actions.Contains(action.ActionName))
        {
            return;
        }

        // Recursive listings are queries, already restricted by the repository.
        var arguments = context.ActionArguments;
        if (arguments.TryGetValue("recursive", out var recursive) && recursive is true)
        {
            return;
        }

        // As the repository does: the rules of the user the listing is made for.
        var userId = arguments.TryGetValue("userId", out var value) && value is Guid id && id != Guid.Empty ? id : (Guid?)null;
        var hidden = _policy.Current(userId).HiddenItemIds;
        if (hidden.Count == 0)
        {
            return;
        }

        var requested = arguments.TryGetValue(ExcludeArgument, out var excluded) && excluded is Guid[] ids ? ids : [];
        arguments[ExcludeArgument] = requested.Union(hidden).ToArray();
    }

    public void OnActionExecuted(ActionExecutedContext context)
    {
    }
}
