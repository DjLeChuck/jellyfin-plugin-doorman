using System.Net;
using Jellyfin.Plugin.Doorman.Zones;
using MediaBrowser.Common.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Jellyfin.Plugin.Doorman.Tests;

public class ProxyDetectionTests
{
    [Theory]
    [InlineData("::ffff:192.168.0.2", true, true, "192.168.0.2")]
    [InlineData("192.168.0.2", true, false, null)]
    [InlineData("172.16.14.1", false, true, "172.16.14.1")]
    [InlineData("fd00::1", false, true, "fd00::1")]
    [InlineData("198.51.100.4", false, true, null)]
    [InlineData("198.51.100.4", true, true, "198.51.100.4")]
    public void AForwardedHeaderRevealsAProxy(string address, bool local, bool forwarded, string? proxy)
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse(address);
        if (forwarded)
        {
            context.Request.Headers["X-Forwarded-For"] = "203.0.113.7";
        }

        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(context);
        var network = Substitute.For<INetworkManager>();
        network.IsInLocalNetwork(Arg.Any<IPAddress>()).Returns(local);
        var resolver = new NetworkZoneResolver(accessor, network, NullLogger<NetworkZoneResolver>.Instance);

        resolver.ResolveZone();

        Assert.Equal(proxy, resolver.UndeclaredProxy);
    }
}
