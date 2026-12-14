using System;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.NetworkAccess.Diagnostics;
using Jellyfin.Plugin.NetworkAccess.Infrastructure;
using Jellyfin.Plugin.NetworkAccess.Interception;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Persistence;
using MediaBrowser.Model.Plugins;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.NetworkAccess.Index;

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

    public Task StopAsync(CancellationToken cancellationToken)
    {
        _libraryManager.ItemAdded -= OnLibraryChanged;
        _libraryManager.ItemUpdated -= OnLibraryChanged;
        _libraryManager.ItemRemoved -= OnLibraryChanged;
        if (Plugin.Instance is { } plugin)
        {
            plugin.ConfigurationChanged -= OnConfigurationChanged;
        }

        _stopping.Cancel();
        return Task.CompletedTask;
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
            VerifyDecorations();

            if (!_index.IsBuilt)
            {
                _index.Rebuild();
            }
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
    private void VerifyDecorations()
    {
        Check("IItemRepository (DI)", _serviceProvider.GetService<IItemRepository>() is ItemRepositoryInterceptor);
        Check("IItemQueryHelpers (DI)", _serviceProvider.GetService<IItemQueryHelpers>() is ItemQueryHelpersInterceptor);
        Check("IMediaSourceManager (DI)", _serviceProvider.GetService<IMediaSourceManager>() is MediaSourceManagerInterceptor);
        Check("IUserViewManager (DI)", _serviceProvider.GetService<IUserViewManager>() is UserViewManagerInterceptor);
        if (!DatabaseOptionsConfiguration.JsonCollectionsApplied)
        {
            DecorationStatus.Report("EF Core collection mode", "JSON mode not applied: more than ~32000 hidden items would make remote requests fail");
        }

        // BaseItem keeps its own static references: they must point at the decorators too.
        Check("BaseItem.ItemRepository", BaseItem.ItemRepository is ItemRepositoryInterceptor);
        Check("BaseItem.MediaSourceManager", BaseItem.MediaSourceManager is MediaSourceManagerInterceptor);
        Check("Folder.UserViewManager", Folder.UserViewManager is UserViewManagerInterceptor);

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
