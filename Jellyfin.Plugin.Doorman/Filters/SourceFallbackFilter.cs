using System;
using Jellyfin.Plugin.Doorman.Policy;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Jellyfin.Plugin.Doorman.Filters;

// A client playing a card of a blocked version (Continue watching keeps it, to keep the position) asks
// PlaybackInfo for that very source. The source is hidden from the answer, which would leave nothing to play:
// forget the choice so that the allowed versions are offered.
public class SourceFallbackFilter : IActionFilter
{
    // The body of POST PlaybackInfo. Jellyfin.Api is not referenced by plugins.
    internal const string RequestTypeName = "Jellyfin.Api.Models.MediaInfoDtos.PlaybackInfoDto, Jellyfin.Api";

    internal const string ControllerTypeName = "Jellyfin.Api.Controllers.MediaInfoController, Jellyfin.Api";
    internal const string ActionName = "GetPostedPlaybackInfo";

    // Also accepted in the query string, where it wins over the body.
    internal const string SourceArgument = "mediaSourceId";

    private readonly AccessPolicy _policy;

    public SourceFallbackFilter(AccessPolicy policy)
    {
        _policy = policy;
    }

    public void OnActionExecuting(ActionExecutingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (IsPlaybackInfo(context.ActionDescriptor)
            && context.ActionArguments.TryGetValue(SourceArgument, out var requested)
            && requested is string fromQuery
            && _policy.Current().IsBlockedVersion(fromQuery))
        {
            context.ActionArguments[SourceArgument] = null;
        }

        foreach (var argument in context.ActionArguments.Values)
        {
            if (argument?.GetType() is { Name: "PlaybackInfoDto" } type
                && type.GetProperty("MediaSourceId") is { } property
                && property.GetValue(argument) is string mediaSourceId
                && _policy.Current().IsBlockedVersion(mediaSourceId))
            {
                property.SetValue(argument, null);
            }
        }
    }

    internal static bool IsPlaybackInfo(ActionDescriptor action)
        => action is ControllerActionDescriptor { ControllerName: "MediaInfo", ActionName: ActionName };

    public void OnActionExecuted(ActionExecutedContext context)
    {
    }
}
