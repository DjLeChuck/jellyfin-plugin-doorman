using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Plugin.Doorman.Diagnostics;
using Jellyfin.Plugin.Doorman.Filters;
using Jellyfin.Plugin.Doorman.Index;
using Jellyfin.Plugin.Doorman.Infrastructure;
using Jellyfin.Plugin.Doorman.Interception;
using Jellyfin.Plugin.Doorman.Policy;
using Jellyfin.Plugin.Doorman.Zones;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Persistence;
using MediaBrowser.Controller.Plugins;
using MediaBrowser.Controller.TV;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.Doorman;

public class PluginServiceRegistrator : IPluginServiceRegistrator
{
    private static readonly Type[] _filters = [typeof(AccessGuardFilter), typeof(SourceFallbackFilter), typeof(BrowseExclusionFilter), typeof(PlaylistFilter)];

    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        serviceCollection.AddSingleton<NetworkZoneResolver>();
        serviceCollection.AddSingleton<RestrictionIndex>();
        serviceCollection.AddSingleton<AccessPolicy>();
        serviceCollection.AddHostedService<IndexMaintenanceService>();

        // The decorated APIs are not public: report any method that moved in this Jellyfin version.
        VerifyAbi();

        // Plugin services are registered after the core's, so the core's registrations can be decorated.
        Decorate<IItemRepository>(
            serviceCollection,
            (sp, inner) => ItemRepositoryInterceptor.Wrap(inner, sp.GetRequiredService<AccessPolicy>()));

        // Lifts SQLite's 32766-parameter limit: see DatabaseOptionsConfiguration.
        DatabaseOptionsConfiguration.Register(serviceCollection);

        Decorate<IItemQueryHelpers>(
            serviceCollection,
            (sp, inner) => ItemQueryHelpersInterceptor.Wrap(inner, sp.GetRequiredService<AccessPolicy>()));

        Decorate<IMediaSourceManager>(
            serviceCollection,
            (sp, inner) => MediaSourceManagerInterceptor.Wrap(inner, sp.GetRequiredService<AccessPolicy>()));

        Decorate<IUserViewManager>(
            serviceCollection,
            (sp, inner) => UserViewManagerInterceptor.Wrap(inner, sp.GetRequiredService<AccessPolicy>()));

        Decorate<ITVSeriesManager>(
            serviceCollection,
            (sp, inner) => TvSeriesManagerInterceptor.Wrap(
                inner,
                sp.GetRequiredService<AccessPolicy>(),
                id => sp.GetRequiredService<ILibraryManager>().GetItemById(id)));

        foreach (var filter in _filters)
        {
            serviceCollection.AddSingleton(filter);
        }

        // PostConfigure, not Configure: plugins register before AddJellyfinApi, so a Configure would run
        // before the MVC setup and the filter would be lost.
        serviceCollection.PostConfigure<MvcOptions>(options =>
        {
            foreach (var filter in _filters)
            {
                options.Filters.AddService(filter);
            }
        });
    }

    internal static IEnumerable<Type> MissingFilters(IEnumerable<IFilterMetadata> registered)
        => _filters.Except(registered.OfType<ServiceFilterAttribute>().Select(f => f.ServiceType));

    private static void Decorate<TService>(IServiceCollection services, Func<IServiceProvider, TService, TService> decorate)
        where TService : class
    {
        if (!services.TryDecorate(decorate))
        {
            DecorationStatus.Report(typeof(TService).Name, "not registered by the core, cannot decorate");
        }
    }

    private static void VerifyAbi()
    {
        foreach (var missing in InterceptingProxy.FindMissingMethods<IItemQueryHelpers>([.. ItemQueryHelpersInterceptor.FilteredMethods]))
        {
            DecorationStatus.Report($"IItemQueryHelpers.{missing}", "method not found, Jellyfin ABI changed");
        }

        foreach (var missing in InterceptingProxy.FindMissingMethods<IMediaSourceManager>(
                     nameof(IMediaSourceManager.GetStaticMediaSources),
                     nameof(IMediaSourceManager.GetPlaybackMediaSources),
                     nameof(IMediaSourceManager.GetMediaSource)))
        {
            DecorationStatus.Report($"IMediaSourceManager.{missing}", "method not found, Jellyfin ABI changed");
        }

        foreach (var missing in InterceptingProxy.FindMissingMethods<IUserViewManager>(nameof(IUserViewManager.GetUserViews)))
        {
            DecorationStatus.Report($"IUserViewManager.{missing}", "method not found, Jellyfin ABI changed");
        }

        foreach (var missing in InterceptingProxy.FindMissingMethods<ITVSeriesManager>(nameof(ITVSeriesManager.GetNextUp)))
        {
            DecorationStatus.Report($"ITVSeriesManager.{missing}", "method not found, Jellyfin ABI changed");
        }
    }
}
