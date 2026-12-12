using System;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.NetworkAccess.Infrastructure;

internal static class ServiceCollectionDecoration
{
    public static bool TryDecorate<TService>(
        this IServiceCollection services,
        Func<IServiceProvider, TService, TService> decorate)
        where TService : class
    {
        // The last registration wins in DI, so that is the one to decorate.
        for (var i = services.Count - 1; i >= 0; i--)
        {
            var original = services[i];
            if (original.ServiceType != typeof(TService) || original.IsKeyedService)
            {
                continue;
            }

            // Replace the descriptor, whatever its kind (type, factory or instance): some core services, such as
            // IMediaSourceManager, are registered by interface only and cannot be resolved as a concrete type.
            services[i] = ServiceDescriptor.Describe(
                typeof(TService),
                sp => decorate(sp, (TService)CreateOriginal(sp, original)),
                original.Lifetime);
            return true;
        }

        return false;
    }

    private static object CreateOriginal(IServiceProvider sp, ServiceDescriptor descriptor)
    {
        if (descriptor.ImplementationInstance is not null)
        {
            return descriptor.ImplementationInstance;
        }

        if (descriptor.ImplementationFactory is not null)
        {
            return descriptor.ImplementationFactory(sp);
        }

        return ActivatorUtilities.CreateInstance(sp, descriptor.ImplementationType!);
    }
}
