using System;
using System.Collections.Generic;
using Jellyfin.Plugin.Doorman.Filters;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Xunit;

namespace Jellyfin.Plugin.Doorman.Tests;

public sealed class SourceFallbackTests : IDisposable
{
    private readonly Library _library = new();
    private readonly Index.RestrictionIndex _index;

    public SourceFallbackTests()
    {
        _index = _library.Index();
    }

    public void Dispose() => _index.Dispose();

    [Fact]
    public void BlockedSourceIsForgotten()
        => Assert.Null(Requested(remote: true, _library.LocalMixed4K.Id));

    [Fact]
    public void AllowedSourceIsKept()
        => Assert.Equal(_library.LocalMixedAlt1080.Id.ToString("N"), Requested(remote: true, _library.LocalMixedAlt1080.Id));

    [Fact]
    public void NothingChangesOnTheLan()
        => Assert.Equal(_library.LocalMixed4K.Id.ToString("N"), Requested(remote: false, _library.LocalMixed4K.Id));

    [Fact]
    public void BlockedSourceInTheQueryStringIsForgotten()
    {
        var arguments = new Dictionary<string, object?> { ["mediaSourceId"] = _library.LocalMixed4K.Id.ToString("N") };
        var action = new ControllerActionDescriptor { ControllerName = "MediaInfo", ActionName = "GetPostedPlaybackInfo" };
        var context = new ActionExecutingContext(new ActionContext(new DefaultHttpContext(), new RouteData(), action), [], arguments, controller: new object());

        new SourceFallbackFilter(Requests.Remote(_index)).OnActionExecuting(context);

        Assert.Null(arguments["mediaSourceId"]);
    }

    private string? Requested(bool remote, Guid source)
    {
        var request = new PlaybackInfoDto { MediaSourceId = source.ToString("N") };
        var context = new ActionExecutingContext(
            new ActionContext(new DefaultHttpContext(), new RouteData(), new ActionDescriptor()),
            [],
            new Dictionary<string, object?> { ["playbackInfoDto"] = request },
            controller: new object());

        new SourceFallbackFilter(remote ? Requests.Remote(_index) : Requests.Local(_index)).OnActionExecuting(context);

        return request.MediaSourceId;
    }

    // Stands for the class of Jellyfin.Api, found by name.
    private sealed class PlaybackInfoDto
    {
        public string? MediaSourceId { get; set; }
    }
}
