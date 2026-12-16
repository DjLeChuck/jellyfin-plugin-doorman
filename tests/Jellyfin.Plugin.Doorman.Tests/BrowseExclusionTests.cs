using System;
using System.Collections.Generic;
using Jellyfin.Plugin.Doorman.Filters;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Xunit;

namespace Jellyfin.Plugin.Doorman.Tests;

public sealed class BrowseExclusionTests : IDisposable
{
    private readonly Library _library = new();
    private readonly Index.RestrictionIndex _index;

    public BrowseExclusionTests()
    {
        _index = _library.Index();
    }

    public void Dispose() => _index.Dispose();

    [Theory]
    [InlineData("GetItems", null)]
    [InlineData("GetItems", false)]
    [InlineData("GetItemsByUserIdLegacy", null)]
    public void HiddenItemsAreExcludedFromANonRecursiveListing(string action, bool? recursive)
    {
        var requested = Guid.NewGuid();

        var excluded = Excluded(remote: true, action, recursive, [requested]);

        Assert.Contains(requested, excluded);
        Assert.Contains(_library.UhdOnly.Id, excluded);
        Assert.Contains(_library.Series4K, excluded);
        Assert.DoesNotContain(_library.MergedPrimary4K.Id, excluded);
    }

    [Theory]
    [InlineData(true, "GetItems", true)]
    [InlineData(true, "GetResumeItems", null)]
    [InlineData(false, "GetItems", null)]
    public void OtherRequestsAreLeftAlone(bool remote, string action, bool? recursive)
        => Assert.Empty(Excluded(remote, action, recursive, []));

    private Guid[] Excluded(bool remote, string action, bool? recursive, Guid[] requested)
    {
        var descriptor = new ControllerActionDescriptor { ControllerName = "Items", ActionName = action };
        var context = new ActionExecutingContext(
            new Microsoft.AspNetCore.Mvc.ActionContext(new DefaultHttpContext(), new RouteData(), descriptor),
            [],
            new Dictionary<string, object?> { ["recursive"] = recursive, ["excludeItemIds"] = requested },
            controller: new object());

        new BrowseExclusionFilter(remote ? Requests.Remote(_index) : Requests.Local(_index)).OnActionExecuting(context);

        return (Guid[])context.ActionArguments["excludeItemIds"]!;
    }
}
