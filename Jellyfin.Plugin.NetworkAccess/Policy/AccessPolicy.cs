using System;
using Jellyfin.Plugin.NetworkAccess.Index;
using Jellyfin.Plugin.NetworkAccess.Zones;
using Microsoft.AspNetCore.Http;

namespace Jellyfin.Plugin.NetworkAccess.Policy;

// What the current request may not see: the single entry point of the decorators and of the guard filter.
public class AccessPolicy
{
    // InternalClaimTypes.UserId in Jellyfin.Api, which plugins do not reference.
    internal const string UserIdClaim = "Jellyfin-UserId";

    private readonly NetworkZoneResolver _zone;
    private readonly RestrictionIndex _index;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public AccessPolicy(NetworkZoneResolver zone, RestrictionIndex index, IHttpContextAccessor httpContextAccessor)
    {
        _zone = zone;
        _index = index;
        _httpContextAccessor = httpContextAccessor;
    }

    // userId is the user a query is made for; without it, the authenticated user of the request is used.
    public IndexSnapshot Current(Guid? userId = null, UnknownUser unknownUser = UnknownUser.AllRules)
    {
        var zone = _zone.ResolveZone();
        return zone is null
            ? IndexSnapshot.Empty
            : _index.SnapshotFor(zone, userId ?? AuthenticatedUser(), unknownUser);
    }

    private Guid? AuthenticatedUser()
    {
        var claim = _httpContextAccessor.HttpContext?.User.FindFirst(UserIdClaim)?.Value;
        // API keys authenticate with an empty user id.
        return Guid.TryParse(claim, out var id) && id != Guid.Empty ? id : null;
    }
}
