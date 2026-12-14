using Jellyfin.Plugin.NetworkAccess.Diagnostics;
using Jellyfin.Plugin.NetworkAccess.Filters;
using Jellyfin.Plugin.NetworkAccess.Index;
using Jellyfin.Plugin.NetworkAccess.Infrastructure;
using Jellyfin.Plugin.NetworkAccess.Interception;
using Jellyfin.Plugin.NetworkAccess.Policy;
using Jellyfin.Plugin.NetworkAccess.Zones;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Persistence;
using MediaBrowser.Controller.Plugins;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.NetworkAccess;

public class PluginServiceRegistrator : IPluginServiceRegistrator
{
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

        serviceCollection.AddSingleton<AccessGuardFilter>();
        // PostConfigure, not Configure: plugins register before AddJellyfinApi, so a Configure would run
        // before the MVC setup and the filter would be lost.
        serviceCollection.PostConfigure<MvcOptions>(options => options.Filters.AddService<AccessGuardFilter>());
    }

    private static void Decorate<TService>(IServiceCollection services, System.Func<System.IServiceProvider, TService, TService> decorate)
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
    }
}
