using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Jellyfin.Plugin.NetworkAccess.Configuration;
using Jellyfin.Plugin.NetworkAccess.Filters;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Jellyfin.Plugin.NetworkAccess.Tests;

public class GuardFilterTests
{
    private readonly Library _library = new();

    private Guid Mixed => _library.MergedPrimary4K.Id;

    [Fact]
    public void HiddenItemsAreDenied()
        => Assert.NotNull(Deny($"/Items/{_library.UhdOnly.Id}", [("itemId", _library.UhdOnly.Id.ToString())]));

    [Fact]
    public void MixedMovieStaysReachable()
    {
        Assert.Null(Deny($"/Items/{Mixed}", [("itemId", Mixed.ToString())]));

        // Without a source, the core picks the first allowed one.
        Assert.Null(Deny($"/Videos/{Mixed}/stream", [("itemId", Mixed.ToString())]));
        Assert.Null(Deny($"/Videos/{Mixed}/stream", [("itemId", Mixed.ToString())], $"?MediaSourceId={_library.MergedAlt1080.Id:N}"));
        Assert.Null(Deny($"/Items/{_library.MergedAlt1080.Id}/Download", [("itemId", _library.MergedAlt1080.Id.ToString())]));
    }

    [Fact]
    public void BlockedVersionIsDeniedByEveryRoute()
    {
        Assert.NotNull(Deny($"/Videos/{Mixed}/stream", [("itemId", Mixed.ToString())], $"?mediaSourceId={Mixed:N}"));
        Assert.NotNull(Deny($"/Items/{Mixed}/Download", [("itemId", Mixed.ToString())]));
        Assert.NotNull(Deny("/Videos/x/y/Subtitles/0/Stream.srt", [("routeItemId", Mixed.ToString()), ("routeMediaSourceId", Mixed.ToString("N"))]));
    }

    [Fact]
    public void ListingAHiddenParentIsDenied()
    {
        Assert.NotNull(Deny("/Genres", [], $"?parentId={_library.Series4K:N}"));
        Assert.Null(Deny("/Genres", [], $"?parentId={_library.SeriesMixed:N}"));
    }

    [Theory]
    [InlineData("/Videos/x/stream", true)]
    [InlineData("/Items/x/Images/Primary", false)]
    public async Task AnonymousRequestsAgainstARuleWithExceptions(string path, bool denied)
    {
        var rules = new PluginConfiguration().Rules;
        rules[0].Users = [Guid.NewGuid()];
        using var index = _library.Index(new PluginConfiguration { Rules = rules });
        var policy = Requests.Policy(index, NetworkZone.Remote);
        var filter = new AccessGuardFilter(policy, NullLogger<AccessGuardFilter>.Instance);
        var context = Context(path, [("itemId", _library.UhdOnly.Id.ToString())], null);

        await filter.OnResourceExecutionAsync(context, () => Task.FromResult<ResourceExecutedContext>(null!));

        Assert.Equal(denied, context.Result is NotFoundResult);
    }

    private static ResourceExecutingContext Context(string path, (string Key, string Value)[] route, string? query)
    {
        var http = new DefaultHttpContext();
        http.Request.Path = path;
        if (query is not null)
        {
            http.Request.QueryString = new QueryString(query);
        }

        var routeData = new RouteData();
        foreach (var (key, value) in route)
        {
            routeData.Values[key] = value;
        }

        return new ResourceExecutingContext(new ActionContext(http, routeData, new ActionDescriptor()), new List<IFilterMetadata>(), new List<IValueProviderFactory>());
    }

    private string? Deny(string path, (string Key, string Value)[] route, string? query = null)
        => AccessGuardFilter.GetDenyReason(Context(path, route, query), _library.Snapshot);
}
