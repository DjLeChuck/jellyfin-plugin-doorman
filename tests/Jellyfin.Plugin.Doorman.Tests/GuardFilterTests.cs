using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Jellyfin.Plugin.Doorman.Configuration;
using Jellyfin.Plugin.Doorman.Filters;
using Jellyfin.Plugin.Doorman.Index;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Jellyfin.Plugin.Doorman.Tests;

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
        Assert.Null(Deny($"/Items/{_library.MergedAlt1080.Id}/Download", [("itemId", _library.MergedAlt1080.Id.ToString())], action: "GetDownload"));
    }

    [Fact]
    public void BlockedVersionIsDeniedByEveryRoute()
    {
        Assert.NotNull(Deny($"/Videos/{Mixed}/stream", [("itemId", Mixed.ToString())], $"?mediaSourceId={Mixed:N}"));
        Assert.NotNull(Deny($"/Items/{Mixed}/Download", [("itemId", Mixed.ToString())], action: "GetDownload"));
        Assert.NotNull(Deny("/Videos/x/y/Subtitles/0/Stream.srt", [("routeItemId", Mixed.ToString()), ("routeMediaSourceId", Mixed.ToString("N"))]));
    }

    [Theory]
    [InlineData("/Items/{0}/Download/", "GetDownload")]
    [InlineData("/items/{0}/download", "GetDownload")]
    [InlineData("/Items/{0}/File/", "GetFile")]
    public void BlockedVersionFileIsDeniedHoweverThePathIsWritten(string path, string action)
        => Assert.NotNull(Deny(string.Format(CultureInfo.InvariantCulture, path, Mixed), [("itemId", Mixed.ToString())], action: action));

    [Fact]
    public void ListingAHiddenParentIsDenied()
    {
        Assert.NotNull(Deny("/Genres", [], $"?parentId={_library.Series4K:N}"));
        Assert.Null(Deny("/Genres", [], $"?parentId={_library.SeriesMixed:N}"));
    }

    [Theory]
    [InlineData("?parentId={0}&parentId=x")]
    [InlineData("?parentId=x&parentId={0}")]
    [InlineData("?ParentId={0}&parentid=x")]
    public void ARepeatedParentIsDenied(string query)
        => Assert.NotNull(Deny("/Genres", [], string.Format(CultureInfo.InvariantCulture, query, _library.Series4K)));

    [Theory]
    [InlineData("?mediaSourceId={0}&mediaSourceId=x")]
    [InlineData("?mediaSourceId=x&MediaSourceId={0}")]
    public void ARepeatedMediaSourceIsDenied(string query)
        => Assert.NotNull(Deny($"/Videos/{Mixed}/Trickplay/320/0.jpg", [("itemId", Mixed.ToString())], string.Format(CultureInfo.InvariantCulture, query, Mixed)));

    [Fact]
    public void PlaybackInfoIsLeftToTheSourceFallback()
    {
        var context = Context($"/Items/{Mixed}/PlaybackInfo", [("itemId", Mixed.ToString())], $"?MediaSourceId={Mixed:N}");
        context.ActionDescriptor = new ControllerActionDescriptor { ControllerName = "MediaInfo", ActionName = "GetPostedPlaybackInfo" };

        Assert.Null(AccessGuardFilter.GetDenyReason(context, _library.Snapshot));
    }

    [Fact]
    public async Task ARequestNamingNothingDoesNotNeedTheIndex()
    {
        using var index = new RestrictionIndex(new ServiceCollection().BuildServiceProvider(), NullLogger<RestrictionIndex>.Instance, () => new PluginConfiguration());
        var filter = new AccessGuardFilter(Requests.Remote(index), NullLogger<AccessGuardFilter>.Instance);
        var passed = false;

        await filter.OnResourceExecutionAsync(Context("/Users/AuthenticateByName", [], null), () =>
        {
            passed = true;
            return Task.FromResult<ResourceExecutedContext>(null!);
        });

        Assert.True(passed);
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

    private static ResourceExecutingContext Context(string path, (string Key, string Value)[] route, string? query, string? action = null)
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

        return new ResourceExecutingContext(new ActionContext(http, routeData, action is null ? new ActionDescriptor() : new ControllerActionDescriptor { ControllerName = "Library", ActionName = action }), new List<IFilterMetadata>(), new List<IValueProviderFactory>());
    }

    private string? Deny(string path, (string Key, string Value)[] route, string? query = null, string? action = null)
        => AccessGuardFilter.GetDenyReason(Context(path, route, query, action), _library.Snapshot);
}
