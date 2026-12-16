using System;
using Jellyfin.Plugin.Doorman.Configuration;
using Jellyfin.Plugin.Doorman.Index;
using Jellyfin.Plugin.Doorman.Zones;
using Microsoft.AspNetCore.Http;

namespace Jellyfin.Plugin.Doorman.Policy;

// What the current request may not see: the single entry point of the decorators and of the guard filter.
public class AccessPolicy
{
    // InternalClaimTypes.UserId in Jellyfin.Api, which plugins do not reference.
    internal const string UserIdClaim = "Jellyfin-UserId";

    // UserRoles.Administrator in Jellyfin.Api.
    internal const string AdministratorRole = "Administrator";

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
        if (zone is null)
        {
            return IndexSnapshot.Empty;
        }

        try
        {
            return _index.SnapshotFor(zone, userId ?? AuthenticatedUser(), unknownUser);
        }
        catch (IndexUnavailableException) when (zone == NetworkZone.Lan && IsAdministrator())
        {
            // Everyone else is refused; an administrator at home still gets in, to repair the configuration.
            return IndexSnapshot.Empty;
        }
    }

    // A signed-in administrator, which an API key is not.
    private bool IsAdministrator()
        => AuthenticatedUser() is not null && _httpContextAccessor.HttpContext?.User.IsInRole(AdministratorRole) == true;

    private Guid? AuthenticatedUser()
    {
        var claim = _httpContextAccessor.HttpContext?.User.FindFirst(UserIdClaim)?.Value;
        // API keys authenticate with an empty user id.
        return Guid.TryParse(claim, out var id) && id != Guid.Empty ? id : null;
    }
}
