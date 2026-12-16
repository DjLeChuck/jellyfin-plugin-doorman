using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Jellyfin.Database.Implementations;
using Jellyfin.Plugin.Doorman.Index;
using Jellyfin.Plugin.Doorman.Infrastructure;
using Jellyfin.Plugin.Doorman.Interception;
using Jellyfin.Plugin.Doorman.Policy;
using Jellyfin.Plugin.Doorman.Zones;
using MediaBrowser.Common.Net;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace Jellyfin.Plugin.Doorman.Tests;

public class WiringTests
{
    public interface ISample
    {
        string Name { get; }
    }

    [Fact]
    public void CoreServicesAreDecoratedWithoutACycle()
    {
        var library = new Library();
        var libraryManager = library.LibraryManager();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddHttpContextAccessor();
        services.AddSingleton(Substitute.For<INetworkManager>());
        services.AddSingleton<IItemRepository>(_ => Substitute.For<IItemRepository>());

        // As in the core: the library manager depends on the repository.
        services.AddSingleton<ILibraryManager>(sp =>
        {
            _ = sp.GetRequiredService<IItemRepository>();
            return libraryManager;
        });
        services.AddSingleton<IDbContextFactory<JellyfinDbContext>>(_ => library.Database());
        services.AddSingleton<NetworkZoneResolver>();
        services.AddSingleton<RestrictionIndex>();
        services.AddSingleton<AccessPolicy>();

        Assert.True(services.TryDecorate<IItemRepository>((sp, inner) => ItemRepositoryInterceptor.Wrap(inner, sp.GetRequiredService<AccessPolicy>())));
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });

        Assert.IsAssignableFrom<ItemRepositoryInterceptor>(provider.GetRequiredService<IItemRepository>());
        Assert.Equal(library.Videos.Count, provider.GetRequiredService<RestrictionIndex>().Rebuild().Videos.Count);
    }

    [Fact]
    public void ServicesRegisteredByTypeAreDecorated()
    {
        var services = new ServiceCollection().AddSingleton<ISample, Original>();

        Assert.True(services.TryDecorate<ISample>((_, inner) => new Decorated(inner)));

        using var provider = services.BuildServiceProvider();
        Assert.Equal("decorated original", provider.GetRequiredService<ISample>().Name);
    }

    // Only SQLite limits the number of parameters: another database is not reported as missing the JSON mode.
    [Fact]
    public void AnotherDatabaseNeedsNoCollectionMode()
    {
        var services = new ServiceCollection();
        services.AddSingleton(Substitute.For<IJellyfinDatabaseProvider>());
        DatabaseOptionsConfiguration.Register(services);
        services.AddDbContext<JellyfinDbContext>(options => options.UseSqlite("Data Source=:memory:"));
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        _ = scope.ServiceProvider.GetRequiredService<DbContextOptions<JellyfinDbContext>>();

        Assert.True(DatabaseOptionsConfiguration.CollectionsUnlimited);
    }

    [Fact]
    public void UnregisteredFiltersAreFound()
    {
        var options = new MvcOptions();
        Assert.Equal(4, PluginServiceRegistrator.MissingFilters(options.Filters).Count());

        var services = new ServiceCollection();
        services.AddSingleton<IItemRepository>(_ => Substitute.For<IItemRepository>());
        new PluginServiceRegistrator().RegisterServices(services, Substitute.For<IServerApplicationHost>());
        using var provider = services.BuildServiceProvider();

        Assert.Empty(PluginServiceRegistrator.MissingFilters(provider.GetRequiredService<IOptions<MvcOptions>>().Value.Filters));
    }

    [Fact]
    public void MissingServiceIsReported()
        => Assert.False(new ServiceCollection().TryDecorate<ISample>((_, inner) => inner));

    [SuppressMessage("Performance", "CA1812", Justification = "Instantiated by the container, from its type.")]
    private sealed class Original : ISample
    {
        public string Name => "original";
    }

    private sealed class Decorated(ISample inner) : ISample
    {
        public string Name => "decorated " + inner.Name;
    }
}
