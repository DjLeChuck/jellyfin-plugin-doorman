using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;
using Jellyfin.Plugin.Doorman.Configuration;
using Jellyfin.Plugin.Doorman.Diagnostics;
using MediaBrowser.Common.Extensions;
using MediaBrowser.Common.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Doorman.Zones;

public class NetworkZoneResolver
{
    private static readonly object _cacheKey = new();

    // Addresses that no client reaches the server from across the Internet.
    private static readonly IPNetwork[] _privateNetworks =
    [
        IPNetwork.Parse("10.0.0.0/8"), IPNetwork.Parse("172.16.0.0/12"), IPNetwork.Parse("192.168.0.0/16"),
        IPNetwork.Parse("127.0.0.0/8"), IPNetwork.Parse("169.254.0.0/16"), IPNetwork.Parse("::1/128"),
        IPNetwork.Parse("fc00::/7"), IPNetwork.Parse("fe80::/10"),
    ];

    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly INetworkManager _networkManager;
    private readonly ILogger<NetworkZoneResolver> _logger;
    private string? _undeclaredProxy;

    public NetworkZoneResolver(IHttpContextAccessor httpContextAccessor, INetworkManager networkManager, ILogger<NetworkZoneResolver> logger)
    {
        _logger = logger;
        _httpContextAccessor = httpContextAccessor;
        _networkManager = networkManager;
    }

    // The address of a proxy that hides where its clients are, once one has been seen since startup.
    public string? UndeclaredProxy => Volatile.Read(ref _undeclaredProxy);

    // Null means unrestricted: the plugin is disabled, or there is no request (scan, task, index build).
    public virtual string? ResolveZone()
    {
        var configuration = Plugin.CurrentConfiguration;
        var context = _httpContextAccessor.HttpContext;
        if (!configuration.Enabled || context is null)
        {
            return null;
        }

        // Cached per request: the check runs for every query. Locked, since a request may run queries in parallel and
        // Items is not thread safe.
        lock (context.Items)
        {
            if (context.Items.TryGetValue(_cacheKey, out var cached) && cached is string known)
            {
                return known;
            }
        }

        var address = context.GetNormalizedRemoteIP();
        var zone = MatchCustomZone(address, configuration.Zones)
                   ?? (_networkManager.IsInLocalNetwork(address) ? NetworkZone.Lan : NetworkZone.Remote);
        lock (context.Items)
        {
            context.Items[_cacheKey] = zone;
        }

        DetectUndeclaredProxy(context, address, zone);
        return zone;
    }

    // Jellyfin consumes X-Forwarded-For from the proxies it knows. Left on a request, it means that the address may be
    // that of a proxy, hiding where the client is. A remote client with a public address is most likely just behind a
    // proxy of its own. A private address can still be classed Remote: a container network, for one.
    private void DetectUndeclaredProxy(HttpContext context, IPAddress address, string zone)
    {
        if (!context.Request.Headers.ContainsKey("X-Forwarded-For"))
        {
            return;
        }

        var source = address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
        if (zone == NetworkZone.Remote && !_privateNetworks.Any(network => network.Contains(source)))
        {
            return;
        }

        var proxy = source.ToString();
        if (Interlocked.CompareExchange(ref _undeclaredProxy, proxy, null) is null)
        {
            Log.UndeclaredProxy(_logger, proxy, zone);
        }
    }

    internal static string? MatchCustomZone(IPAddress address, IReadOnlyList<NetworkZone> zones)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        foreach (var zone in zones)
        {
            foreach (var subnet in zone.Subnets)
            {
                if (TryParseSubnet(subnet, out var network) && network.Contains(address))
                {
                    return zone.Name;
                }
            }
        }

        return null;
    }

    internal static bool TryParseSubnet(string? text, out IPNetwork network)
    {
        var value = text?.Trim() ?? string.Empty;
        if (!value.Contains('/', StringComparison.Ordinal) && IPAddress.TryParse(value, out var single))
        {
            network = new IPNetwork(single, single.GetAddressBytes().Length * 8);
            return true;
        }

        return IPNetwork.TryParse(value, out network);
    }
}
