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

    public virtual bool IsRestrictedRequest()
    {
        if (!Plugin.CurrentConfiguration.Enabled)
        {
            return false;
        }

        // No HTTP context means a scan, a task or the index build: never restricted.
        var context = _httpContextAccessor.HttpContext;
        if (context is null)
        {
            return false;
        }

        // Cached per request: the check runs for every query.
        if (context.Items.TryGetValue(_cacheKey, out var cached) && cached is bool known)
        {
            return known;
        }

        var remote = !_networkManager.IsInLocalNetwork(context.GetNormalizedRemoteIP());
        context.Items[_cacheKey] = remote;
        return remote;
    }
}
