using System.Linq;
using System.Reflection;
using Jellyfin.Plugin.Doorman.Api;
using MediaBrowser.Common.Api;
using Microsoft.AspNetCore.Authorization;
using Xunit;

namespace Jellyfin.Plugin.Doorman.Tests;

public sealed class ControllerAccessTests
{
    // The API lists hidden titles and tags: administrators only, on every action.
    [Fact]
    public void OnlyAdministratorsReachTheApi()
    {
        var type = typeof(DoormanController);

        Assert.Equal(Policies.RequiresElevation, type.GetCustomAttribute<AuthorizeAttribute>()?.Policy);
        Assert.DoesNotContain(
            type.GetMethods().Cast<MemberInfo>().Append(type),
            member => member.GetCustomAttributes().OfType<IAllowAnonymous>().Any());
    }
}
