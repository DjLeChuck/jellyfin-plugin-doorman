using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Plugin.Doorman.Filters;
using Jellyfin.Plugin.Doorman.Index;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Querying;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Xunit;

namespace Jellyfin.Plugin.Doorman.Tests;

public sealed class PlaylistTests : IDisposable
{
    private readonly Library _library = new();
    private readonly RestrictionIndex _index;

    public PlaylistTests()
    {
        _index = _library.Index();
    }

    // One hidden item between two visible ones.
    private Guid[] Content => [_library.HdOnly.Id, _library.UhdOnly.Id, _library.Unknown.Id];

    public void Dispose() => _index.Dispose();

    [Theory]
    [InlineData(null, null, new[] { 0, 2 })]
    [InlineData(0, 1, new[] { 0 })]
    [InlineData(1, 1, new[] { 2 })]
    [InlineData(2, 5, new int[0])]
    public void PagesAndTotalOnlyCountVisibleItems(int? start, int? limit, int[] expected)
    {
        var (result, arguments) = Items(remote: true, start, limit);

        // The action was asked for everything.
        Assert.Null(arguments["startIndex"]);
        Assert.Null(arguments["limit"]);
        Assert.Equal(2, result.TotalRecordCount);
        Assert.Equal(start ?? 0, result.StartIndex);
        Assert.Equal(expected.Select(i => Content[i]), result.Items.Select(i => i.Id));
    }

    [Fact]
    public void NothingChangesOnTheLan()
    {
        var (result, arguments) = Items(remote: false, 1, 1);

        Assert.Equal(1, arguments["limit"]);
        Assert.Equal(3, result.Items.Count);
    }

    [Fact]
    public void ThePlaylistDoesNotListHiddenIds()
    {
        var playlist = new PlaylistDto { Shares = [], ItemIds = Content };
        var action = Action("GetPlaylist");

        new PlaylistFilter(Requests.Remote(_index)).OnActionExecuted(new ActionExecutedContext(action, [], new object()) { Result = new ObjectResult(playlist) });

        Assert.Equal([_library.HdOnly.Id, _library.Unknown.Id], playlist.ItemIds);
    }

    private static ActionContext Action(string name)
        => new(new DefaultHttpContext(), new RouteData(), new ControllerActionDescriptor { ControllerName = "Playlists", ActionName = name });

    private (QueryResult<BaseItemDto> Result, IDictionary<string, object?> Arguments) Items(bool remote, int? start, int? limit)
    {
        var filter = new PlaylistFilter(remote ? Requests.Remote(_index) : Requests.Local(_index));
        var action = Action("GetPlaylistItems");
        var arguments = new Dictionary<string, object?> { ["startIndex"] = start, ["limit"] = limit };
        filter.OnActionExecuting(new ActionExecutingContext(action, [], arguments, new object()));

        var result = new QueryResult<BaseItemDto>(Content.Select(id => new BaseItemDto { Id = id }).ToList());
        filter.OnActionExecuted(new ActionExecutedContext(action, [], new object()) { Result = new ObjectResult(result) });
        return (result, arguments);
    }
}
