using System;
using System.Security.Claims;
using Jellyfin.Plugin.Doorman.Configuration;
using Jellyfin.Plugin.Doorman.Index;
using Jellyfin.Plugin.Doorman.Policy;
using Jellyfin.Plugin.Doorman.Zones;
using MediaBrowser.Common.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Jellyfin.Plugin.Doorman.Tests;

internal static class Requests
{
    // A policy seen by a request from the given zone; null is a task without a request.
    public static AccessPolicy Policy(RestrictionIndex index, string? zone, Guid? authenticatedUser = null, bool administrator = false)
    {
        var accessor = Substitute.For<IHttpContextAccessor>();
        var context = new DefaultHttpContext();
        if (authenticatedUser is { } user)
        {
            var role = administrator ? AccessPolicy.AdministratorRole : "User";
            context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(AccessPolicy.UserIdClaim, user.ToString("N")), new Claim(ClaimTypes.Role, role)]));
        }

        accessor.HttpContext.Returns(context);
        var resolver = Substitute.For<NetworkZoneResolver>(accessor, Substitute.For<INetworkManager>(), NullLogger<NetworkZoneResolver>.Instance);
        resolver.ResolveZone().Returns(zone);
        return new AccessPolicy(resolver, index, accessor);
    }

    public static AccessPolicy Remote(RestrictionIndex index) => Policy(index, NetworkZone.Remote);

    public static AccessPolicy Local(RestrictionIndex index) => Policy(index, NetworkZone.Lan);
}
