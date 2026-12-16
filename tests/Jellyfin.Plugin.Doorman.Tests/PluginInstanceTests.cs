using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Database.Implementations;
using Jellyfin.Plugin.Doorman.Api;
using Jellyfin.Plugin.Doorman.Configuration;
using Jellyfin.Plugin.Doorman.Diagnostics;
using Jellyfin.Plugin.Doorman.Index;
using Jellyfin.Plugin.Doorman.Zones;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Net;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Serialization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace Jellyfin.Plugin.Doorman.Tests;

// What reads Plugin.Instance, a static: these tests run alone and clear it.
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class PluginInstanceTests : ICollectionFixture<PluginInstance>
{
    public const string Name = "plugin instance";
}

public sealed class PluginInstance : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("doorman-tests");

    public PluginInstance()
    {
        var paths = Substitute.For<IApplicationPaths>();
        paths.PluginsPath.Returns(_folder.FullName);
        paths.PluginConfigurationsPath.Returns(_folder.FullName);
        Plugin = new Plugin(paths, Substitute.For<IXmlSerializer>());
    }

    public Plugin Plugin { get; }

    public void Configure(PluginConfiguration configuration) => Plugin.UpdateConfiguration(configuration);

    public void Dispose()
    {
        typeof(Plugin).GetProperty(nameof(Plugin.Instance))!.SetValue(null, null);
        _folder.Delete(recursive: true);
    }
}

[Collection(PluginInstanceTests.Name)]
public sealed class ZoneResolutionTests(PluginInstance plugin)
{
    [Theory]
    [InlineData("100.64.1.2", false, "VPN")]
    [InlineData("::ffff:100.64.1.2", false, "VPN")]
    [InlineData("192.168.0.9", true, "Guests")]
    [InlineData("192.168.0.2", true, NetworkZone.Lan)]
    [InlineData("198.51.100.4", false, NetworkZone.Remote)]
    public void CustomZonesComeBeforeLanAndRemote(string address, bool local, string expected)
    {
        plugin.Configure(Zones());

        Assert.Equal(expected, Resolver(Context(address), local).ResolveZone());
    }

    [Fact]
    public void TheFirstMatchingZoneWins()
    {
        plugin.Configure(new PluginConfiguration
        {
            Zones = [new NetworkZone { Name = "First", Subnets = ["10.0.0.0/8"] }, new NetworkZone { Name = "Second", Subnets = ["10.0.0.1"] }],
        });

        Assert.Equal("First", Resolver(Context("10.0.0.1"), local: true).ResolveZone());
    }

    [Fact]
    public void NothingIsRestrictedWithoutARequestOrWhenDisabled()
    {
        plugin.Configure(Zones());
        Assert.Null(Resolver(null, local: false).ResolveZone());

        plugin.Configure(new PluginConfiguration { Enabled = false });
        Assert.Null(Resolver(Context("198.51.100.4"), local: false).ResolveZone());
    }

    [Fact]
    public void TheZoneIsKeptForTheWholeRequest()
    {
        plugin.Configure(Zones());
        var context = Context("198.51.100.4");
        var resolver = Resolver(context, local: false);
        Assert.Equal(NetworkZone.Remote, resolver.ResolveZone());

        context.Connection.RemoteIpAddress = IPAddress.Parse("100.64.1.2");

        Assert.Equal(NetworkZone.Remote, resolver.ResolveZone());
    }

    private static PluginConfiguration Zones() => new()
    {
        Zones = [new NetworkZone { Name = "VPN", Subnets = ["100.64.0.0/10"] }, new NetworkZone { Name = "Guests", Subnets = ["not an address", "192.168.0.9"] }],
    };

    private static DefaultHttpContext Context(string address)
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse(address);
        return context;
    }

    private static NetworkZoneResolver Resolver(HttpContext? context, bool local)
    {
        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(context);
        var network = Substitute.For<INetworkManager>();
        network.IsInLocalNetwork(Arg.Any<IPAddress>()).Returns(local);
        return new NetworkZoneResolver(accessor, network, NullLogger<NetworkZoneResolver>.Instance);
    }
}

[Collection(PluginInstanceTests.Name)]
public sealed class ControllerTests(PluginInstance plugin)
{
    private readonly Library _library = new();

    [Fact]
    public void StatusReportsUnknownLibrariesOfEnabledRulesAndTheZone()
    {
        var stale = Guid.NewGuid();
        plugin.Configure(new PluginConfiguration
        {
            Rules =
            [
                new RestrictionRule { Name = "stale", Zones = [NetworkZone.Remote], Libraries = [stale] },
                new RestrictionRule { Name = "off", Enabled = false, Zones = [NetworkZone.Remote], Libraries = [Guid.NewGuid()] },
            ],
        });
        using var index = _library.Index();

        var status = Controller(index, _library.LibraryManager(), NetworkZone.Remote).GetStatus().Value!;

        Assert.Equal([$"rule 'stale': unknown library '{stale}'"], status.ConfigurationProblems);
        Assert.Equal(NetworkZone.Remote, status.Zone);
        Assert.Null(status.IndexError);
    }

    [Fact]
    public void PreviewCountsWhatTheZoneCannotSee()
    {
        var libraryManager = _library.LibraryManager();
        // Two movies and a series that the default rule hides, as the server would return them.
        BaseItem[] items =
        [
            new Movie { Id = _library.UhdOnly.Id, Name = "Film", SortName = "Film" },
            new Movie { Id = _library.Scope4K.Id, Name = "Scope", SortName = "Scope" },
            new Series { Id = _library.Series4K, Name = "Show", SortName = "Show" },
        ];
        libraryManager.GetItemList(Arg.Is<InternalItemsQuery>(q => q.ItemIds.Length > 0))
            .Returns(call => items.Where(i => call.Arg<InternalItemsQuery>().ItemIds.Contains(i.Id)).ToList());

        using var index = _library.Index();
        var controller = Controller(index, libraryManager, NetworkZone.Lan);

        var user = Guid.NewGuid();
        var all = Preview(controller.GetPreview(NetworkZone.Remote, user));
        var found = Preview(controller.GetPreview(NetworkZone.Remote, user, " sco "));
        var lan = Preview(controller.GetPreview(NetworkZone.Lan, user));

        Assert.Equal((2, 1), (all.HiddenMovies, all.HiddenSeries));
        Assert.Equal((2, 1), (all.MatchingMovies, all.MatchingSeries));
        Assert.Equal((2, 1), (found.HiddenMovies, found.HiddenSeries));
        Assert.Equal((1, 0), (found.MatchingMovies, found.MatchingSeries));
        Assert.Equal([_library.Scope4K.Id], found.Movies.Select(m => m.Id));
        Assert.Equal((0, 0), (lan.HiddenMovies, lan.HiddenSeries));

        // One query per preview that hides something, and none per item.
        libraryManager.Received(2).GetItemList(Arg.Is<InternalItemsQuery>(q => q.ItemIds.Length > 0));
        libraryManager.DidNotReceive().GetItemById(Arg.Is<Guid>(id => items.Select(i => i.Id).Contains(id)));
    }

    [Fact]
    public void PreviewOnlyRebuildsForRulesJustSaved()
    {
        plugin.Configure(new PluginConfiguration());
        using var index = new RestrictionIndex(
            new ServiceCollection()
                .AddSingleton(_library.LibraryManager())
                .AddSingleton<IDbContextFactory<JellyfinDbContext>>(_ => _library.Database())
                .BuildServiceProvider(),
            NullLogger<RestrictionIndex>.Instance);
        var controller = Controller(index, _library.LibraryManager(), NetworkZone.Lan);

        controller.GetPreview(NetworkZone.Remote, Guid.NewGuid());
        var built = index.EnsureBuilt();
        controller.GetPreview(NetworkZone.Remote, Guid.NewGuid());
        Assert.Same(built, index.EnsureBuilt());

        plugin.Configure(new PluginConfiguration());
        controller.GetPreview(NetworkZone.Remote, Guid.NewGuid());
        Assert.NotSame(built, index.EnsureBuilt());
    }

    [Fact]
    public void StatusReportsAZoneThatTheResolverIgnores()
    {
        plugin.Configure(new PluginConfiguration { Zones = [new NetworkZone { Name = "VPN", Subnets = ["100.64.0.0/99"] }] });
        using var index = _library.Index();

        var status = Controller(index, _library.LibraryManager(), NetworkZone.Lan).GetStatus().Value!;

        Assert.Equal(["zone 'VPN': InvalidSubnet '100.64.0.0/99'"], status.ConfigurationProblems.Where(p => p.StartsWith("zone", StringComparison.Ordinal)));
    }

    [Fact]
    public void PreviewRefusesAnUnknownZoneOrAMissingUser()
    {
        plugin.Configure(new PluginConfiguration { Zones = [new NetworkZone { Name = "VPN", Subnets = ["100.64.0.0/10"] }] });
        using var index = _library.Index();
        var controller = Controller(index, _library.LibraryManager(), NetworkZone.Lan);
        var user = Guid.NewGuid();

        Assert.IsType<BadRequestResult>(controller.GetPreview("Nowhere", user).Result);
        Assert.IsType<BadRequestResult>(controller.GetPreview(null!, user).Result);
        Assert.IsType<BadRequestResult>(controller.GetPreview(NetworkZone.Remote, Guid.Empty).Result);
        Assert.IsType<PreviewReport>(controller.GetPreview("vpn", user).Value);
    }

    [Fact]
    public void ZoneValidationRefusesANullZone()
    {
        using var index = _library.Index();
        var controller = Controller(index, _library.LibraryManager(), NetworkZone.Lan);

        Assert.IsType<BadRequestResult>(controller.ValidateZones([null!]).Result);
    }

    private static PreviewReport Preview(ActionResult<PreviewReport> result) => result.Value!;

    private static DoormanController Controller(RestrictionIndex index, ILibraryManager libraryManager, string zone)
    {
        var resolver = Substitute.For<NetworkZoneResolver>(Substitute.For<IHttpContextAccessor>(), Substitute.For<INetworkManager>(), NullLogger<NetworkZoneResolver>.Instance);
        resolver.ResolveZone().Returns(zone);
        return new DoormanController(index, resolver, libraryManager);
    }
}

[Collection(PluginInstanceTests.Name)]
public sealed class MaintenanceTests(PluginInstance plugin) : IDisposable
{
    private readonly FakeTime _time = new();
    private readonly ILibraryManager _libraryManager = new Library().LibraryManager();
    private readonly ServiceProvider _services = new ServiceCollection()
        .AddSingleton<IDbContextFactory<JellyfinDbContext>>(_ => new Library().Database())
        .AddSingleton(Options.Create(new MvcOptions()))
        .BuildServiceProvider();

    public void Dispose() => _services.Dispose();

    [Fact]
    public async Task LibraryChangesAndSavedRulesRebuildTheIndex()
    {
        var builds = 0;
        using var services = new ServiceCollection()
            .AddSingleton(_libraryManager)
            .AddSingleton<IDbContextFactory<JellyfinDbContext>>(_ => new Library().Database())
            .BuildServiceProvider();
        using var index = new RestrictionIndex(
            services,
            NullLogger<RestrictionIndex>.Instance,
            () =>
            {
                builds++;
                return new PluginConfiguration();
            },
            _time);
        using var service = Service(index);
        await service.StartAsync(CancellationToken.None);

        // Already built: only a rebuild gives another instance.
        var current = index.EnsureBuilt();
        void Rebuilt(TimeSpan wait)
        {
            _time.Advance(wait);
            var next = index.EnsureBuilt();
            Assert.NotSame(current, next);
            current = next;
        }

        // A change waits for the debounce delay, a saved configuration does not.
        _libraryManager.ItemAdded += Raise.Event<EventHandler<ItemChangeEventArgs>>(_libraryManager, new ItemChangeEventArgs());
        Rebuilt(TimeSpan.FromHours(1));
        _libraryManager.ItemUpdated += Raise.Event<EventHandler<ItemChangeEventArgs>>(_libraryManager, new ItemChangeEventArgs());
        Rebuilt(TimeSpan.FromHours(1));
        _libraryManager.ItemRemoved += Raise.Event<EventHandler<ItemChangeEventArgs>>(_libraryManager, new ItemChangeEventArgs());
        Rebuilt(TimeSpan.FromHours(1));
        plugin.Configure(new PluginConfiguration());
        Rebuilt(TimeSpan.Zero);

        await service.StopAsync(CancellationToken.None);
        var before = builds;
        _libraryManager.ItemRemoved += Raise.Event<EventHandler<ItemChangeEventArgs>>(_libraryManager, new ItemChangeEventArgs());
        plugin.Configure(new PluginConfiguration());
        _time.Advance(TimeSpan.FromHours(1));
        Assert.Equal(before, builds);
    }

    [Fact]
    public void SelfDiagnosticReportsEveryHookThatIsNotInPlace()
    {
        using var index = new Library().Index();
        using var service = Service(index);

        service.VerifyDecorations();

        string[] expected =
        [
            "IItemRepository (DI)", "IItemQueryHelpers (DI)", "IMediaSourceManager (DI)", "IUserViewManager (DI)",
            "ITVSeriesManager (DI)", "BaseItem.ItemRepository", "BaseItem.MediaSourceManager", "Folder.UserViewManager",
            "UserView.TVSeriesManager", "AccessGuardFilter", "SourceFallbackFilter", "BrowseExclusionFilter", "PlaylistFilter",
        ];
        Assert.Empty(expected.Except(DecorationStatus.Problems.Keys));
    }

    private IndexMaintenanceService Service(RestrictionIndex index)
        => new(_libraryManager, index, _services, NullLogger<IndexMaintenanceService>.Instance);
}
