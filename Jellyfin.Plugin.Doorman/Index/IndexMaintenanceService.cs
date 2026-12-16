using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Doorman.Diagnostics;
using Jellyfin.Plugin.Doorman.Filters;
using Jellyfin.Plugin.Doorman.Infrastructure;
using Jellyfin.Plugin.Doorman.Interception;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Persistence;
using MediaBrowser.Controller.TV;
using MediaBrowser.Model.Plugins;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Jellyfin.Plugin.Doorman.Index;

public sealed class IndexMaintenanceService : IHostedService, IDisposable
{
    private static readonly TimeSpan _initialDelay = TimeSpan.FromSeconds(15);

    private readonly ILibraryManager _libraryManager;
    private readonly RestrictionIndex _index;
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<IndexMaintenanceService> _logger;
    private readonly CancellationTokenSource _stopping = new();

    public IndexMaintenanceService(
        ILibraryManager libraryManager,
        RestrictionIndex index,
        IServiceProvider serviceProvider,
        ILogger<IndexMaintenanceService> logger)
    {
        _libraryManager = libraryManager;
        _index = index;
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _libraryManager.ItemAdded += OnLibraryChanged;
        _libraryManager.ItemUpdated += OnLibraryChanged;
        _libraryManager.ItemRemoved += OnLibraryChanged;
        if (Plugin.Instance is { } plugin)
        {
            plugin.ConfigurationChanged += OnConfigurationChanged;
        }

        // Not awaited: startup must not wait for the first index build.
        _ = Task.Run(InitializeAsync, CancellationToken.None);
        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        _libraryManager.ItemAdded -= OnLibraryChanged;
        _libraryManager.ItemUpdated -= OnLibraryChanged;
        _libraryManager.ItemRemoved -= OnLibraryChanged;
        if (Plugin.Instance is { } plugin)
        {
            plugin.ConfigurationChanged -= OnConfigurationChanged;
        }

        await _stopping.CancelAsync().ConfigureAwait(false);
    }

    public void Dispose() => _stopping.Dispose();

    private void OnLibraryChanged(object? sender, ItemChangeEventArgs e) => _index.ScheduleRebuild();

    private void OnConfigurationChanged(object? sender, BasePluginConfiguration e) => _index.RebuildSoon();

    private async Task InitializeAsync()
    {
        try
        {
            // BaseItem.ItemRepository and BaseItem.MediaSourceManager are static fields that ApplicationHost
            // assigns after the services are built: check them once startup is done.
            await Task.Delay(_initialDelay, _stopping.Token).ConfigureAwait(false);
            try
            {
                VerifyDecorations();
            }
#pragma warning disable CA1031
            // A check that cannot run must not leave the status green, nor stop the index build.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                DecorationStatus.Report("self-diagnostic", $"could not run: {ex.Message}");
                Log.InitializationFailed(_logger, ex);
            }

            _index.EnsureBuilt();
        }
        catch (OperationCanceledException)
        {
        }
#pragma warning disable CA1031
        // The index is built on first access instead.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Log.InitializationFailed(_logger, ex);
        }
    }

    // A restriction plugin that silently falls back to "everything open" is the worst failure:
    // every hook that is not in place is reported here and logged.
    internal void VerifyDecorations()
    {
        Check("IItemRepository (DI)", _serviceProvider.GetService<IItemRepository>() is ItemRepositoryInterceptor);
        Check("IItemQueryHelpers (DI)", _serviceProvider.GetService<IItemQueryHelpers>() is ItemQueryHelpersInterceptor);
        Check("IMediaSourceManager (DI)", _serviceProvider.GetService<IMediaSourceManager>() is MediaSourceManagerInterceptor);
        Check("IUserViewManager (DI)", _serviceProvider.GetService<IUserViewManager>() is UserViewManagerInterceptor);
        Check("ITVSeriesManager (DI)", _serviceProvider.GetService<ITVSeriesManager>() is TvSeriesManagerInterceptor);
        var mvc = _serviceProvider.GetRequiredService<IOptions<MvcOptions>>().Value;
        foreach (var filter in PluginServiceRegistrator.MissingFilters(mvc.Filters))
        {
            DecorationStatus.Report(filter.Name, "MVC filter not registered");
        }

        var mediaInfo = Type.GetType(SourceFallbackFilter.ControllerTypeName);
        if (mediaInfo?.GetMethod(SourceFallbackFilter.ActionName)?.GetParameters().Any(p => p.Name == SourceFallbackFilter.SourceArgument) != true)
        {
            DecorationStatus.Report($"MediaInfoController.{SourceFallbackFilter.ActionName}", "not found, playing a blocked version will fail instead of falling back");
        }

        if (Type.GetType(SourceFallbackFilter.RequestTypeName)?.GetProperty("MediaSourceId") is null)
        {
            DecorationStatus.Report("PlaybackInfo request", "not found, playing a blocked version will fail instead of falling back");
        }

        var files = Type.GetType(AccessGuardFilter.FileControllerTypeName);
        foreach (var name in AccessGuardFilter.FileActions.Where(name => files?.GetMethod(name) is null))
        {
            DecorationStatus.Report($"LibraryController.{name}", "not found, blocked versions may be downloadable");
        }

        var items = Type.GetType(BrowseExclusionFilter.ControllerTypeName);
        foreach (var name in BrowseExclusionFilter.Actions.Where(name =>
                     items?.GetMethod(name)?.GetParameters().Any(p => p.Name == BrowseExclusionFilter.ExcludeArgument) != true))
        {
            DecorationStatus.Report($"ItemsController.{name}", "not found, browsing folders and collections may list hidden items");
        }

        var playlists = Type.GetType(PlaylistFilter.ControllerTypeName);
        var paging = playlists?.GetMethod(PlaylistFilter.ItemsAction)?.GetParameters().Select(p => p.Name) ?? [];
        if (PlaylistFilter.PagingArguments.Except(paging).Any() || playlists?.GetMethod(PlaylistFilter.PlaylistAction) is null)
        {
            DecorationStatus.Report("PlaylistsController", "not found, playlists may list hidden items");
        }

        if (!DatabaseOptionsConfiguration.JsonCollectionsApplied)
        {
            DecorationStatus.Report("EF Core collection mode", "JSON mode not applied: more than ~32000 hidden items would make remote requests fail");
        }

        // BaseItem keeps its own static references: they must point at the decorators too.
        Check("BaseItem.ItemRepository", BaseItem.ItemRepository is ItemRepositoryInterceptor);
        Check("BaseItem.MediaSourceManager", BaseItem.MediaSourceManager is MediaSourceManagerInterceptor);
        Check("Folder.UserViewManager", Folder.UserViewManager is UserViewManagerInterceptor);
        Check("UserView.TVSeriesManager", UserView.TVSeriesManager is TvSeriesManagerInterceptor);

        if (DecorationStatus.IsHealthy)
        {
            Log.Healthy(_logger);
        }
        else
        {
            Log.Unhealthy(_logger, DecorationStatus.Summary());
        }
    }

    private static void Check(string component, bool ok)
    {
        if (!ok)
        {
            DecorationStatus.Report(component, "core service is not decorated");
        }
    }
}
