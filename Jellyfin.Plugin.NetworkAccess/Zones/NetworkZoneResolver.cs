using System;
using System.Collections.Generic;
using System.Net;
using Jellyfin.Plugin.NetworkAccess.Configuration;
using MediaBrowser.Common.Extensions;
using MediaBrowser.Common.Net;
using Microsoft.AspNetCore.Http;

namespace Jellyfin.Plugin.NetworkAccess.Zones;

public class NetworkZoneResolver
{
    private static readonly object _cacheKey = new();

    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly INetworkManager _networkManager;

    public NetworkZoneResolver(IHttpContextAccessor httpContextAccessor, INetworkManager networkManager)
    {
        _httpContextAccessor = httpContextAccessor;
        _networkManager = networkManager;
    }

    // Null means unrestricted: the plugin is disabled, or there is no request (scan, task, index build).
    public virtual string? ResolveZone()
    {
        var configuration = Plugin.CurrentConfiguration;
        var context = _httpContextAccessor.HttpContext;
        if (!configuration.Enabled || context is null)
        {
            return null;
        }

        // Cached per request: the check runs for every query.
        if (context.Items.TryGetValue(_cacheKey, out var cached) && cached is string known)
        {
            return known;
        }

        var address = context.GetNormalizedRemoteIP();
        var zone = MatchCustomZone(address, configuration.Zones)
                   ?? (_networkManager.IsInLocalNetwork(address) ? NetworkZone.Lan : NetworkZone.Remote);
        context.Items[_cacheKey] = zone;
        return zone;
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
