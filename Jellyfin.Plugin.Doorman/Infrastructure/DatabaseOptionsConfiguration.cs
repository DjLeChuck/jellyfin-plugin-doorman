using System.Threading;
using Jellyfin.Database.Implementations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.Doorman.Infrastructure;

// EF Core 10 translates ids.Contains(x) to one SQL parameter per value, and SQLite rejects more than
// 32766 parameters per query ("too many SQL variables"). The core translates ExcludeItemIds itself, so
// past ~32000 hidden items every remote query would fail with a 500. Sending collections as a single
// JSON parameter removes the ceiling at a similar cost.
public static class DatabaseOptionsConfiguration
{
    private static int _satisfied;

    // False as long as a database that needs the JSON mode may be without it.
    public static bool CollectionsUnlimited => Volatile.Read(ref _satisfied) == 1;

    public static void Register(IServiceCollection services)
        // Plugins register before AddJellyfinDbContext, so the database provider cannot be decorated. EF Core
        // composes several configurations of one context in registration order: ours runs first and the
        // core's UseSqlite then completes the extension.
        => services.ConfigureDbContext<JellyfinDbContext>((serviceProvider, options) =>
        {
            var provider = serviceProvider.GetService<IJellyfinDatabaseProvider>();
            if (provider is null)
            {
                return;
            }

            // Only SQLite has this limit.
            if (provider.GetType().Name == "SqliteDatabaseProvider")
            {
                options.UseSqlite(sqlite => sqlite.UseParameterizedCollectionMode(ParameterTranslationMode.Parameter));
            }

            Interlocked.Exchange(ref _satisfied, 1);
        });
}
