using System;
using Jellyfin.Plugin.Doorman.Policy;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Jellyfin.Plugin.Doorman.Filters;

// A client playing a card of a blocked version (Continue watching keeps it, to keep the position) asks
// PlaybackInfo for that very source. The source is hidden from the answer, which would leave nothing to play:
// forget the choice so that the allowed versions are offered.
public class SourceFallbackFilter : IActionFilter
{
    // The body of POST PlaybackInfo. Jellyfin.Api is not referenced by plugins.
    internal const string RequestTypeName = "Jellyfin.Api.Models.MediaInfoDtos.PlaybackInfoDto, Jellyfin.Api";

    private readonly AccessPolicy _policy;

    public SourceFallbackFilter(AccessPolicy policy)
    {
        _policy = policy;
    }

    public void OnActionExecuting(ActionExecutingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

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

    public void OnActionExecuted(ActionExecutedContext context)
    {
    }
}
