using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.NetworkAccess.Infrastructure;

// Stands in for the real class, which needs EF Core and is left out of the harness build.
// Its effect is checked against a real instance (tests/local/inflate-db.sh).
internal static class DatabaseOptionsConfiguration
{
    public static bool JsonCollectionsApplied => true;

    public static void Register(IServiceCollection services)
    {
    }
}
