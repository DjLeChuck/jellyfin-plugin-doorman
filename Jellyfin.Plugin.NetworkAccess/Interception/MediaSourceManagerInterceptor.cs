using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Plugin.NetworkAccess.Index;
using Jellyfin.Plugin.NetworkAccess.Infrastructure;
using Jellyfin.Plugin.NetworkAccess.Policy;
using MediaBrowser.Common.Extensions;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Dto;

namespace Jellyfin.Plugin.NetworkAccess.Interception;

public class MediaSourceManagerInterceptor : InterceptingProxy<IMediaSourceManager>
{
    private AccessPolicy _policy = null!;

    public static IMediaSourceManager Wrap(IMediaSourceManager inner, AccessPolicy policy)
        => InterceptingProxy.Create<IMediaSourceManager, MediaSourceManagerInterceptor>(inner, p =>
        {
            p._policy = policy;
        });

    internal static IReadOnlyList<MediaSourceInfo> Restrict(IReadOnlyList<MediaSourceInfo> sources, IndexSnapshot snapshot)
    {
        if (sources.Count == 0 || snapshot.BlockedVersionIds.Count == 0)
        {
            return sources;
        }

        var allowed = sources.Where(s => !snapshot.IsBlockedVersion(s.Id)).ToArray();
        return allowed.Length == sources.Count ? sources : allowed;
    }

    protected override object? Intercept(MethodInfo method, object?[] args)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(args);

        // The user the sources are listed for, when the method takes one.
        var userId = args.OfType<User>().FirstOrDefault()?.Id;

        switch (method.Name)
        {
            case nameof(IMediaSourceManager.GetStaticMediaSources):
                return Restrict((IReadOnlyList<MediaSourceInfo>)Forward(method, args)!, _policy.Current(userId));

            case nameof(IMediaSourceManager.GetPlaybackMediaSources):
                return RestrictAsync((Task<IReadOnlyList<MediaSourceInfo>>)Forward(method, args)!, _policy.Current(userId));

            // An explicit request for a blocked source fails, like in the guard filter.
            case nameof(IMediaSourceManager.GetMediaSource)
                when args.Length > 1 && args[1] is string mediaSourceId && _policy.Current(userId).IsBlockedVersion(mediaSourceId):
                return Task.FromException<MediaSourceInfo>(new ResourceNotFoundException("Media source not available from this network."));

            default:
                return Forward(method, args);
        }
    }

    private static async Task<IReadOnlyList<MediaSourceInfo>> RestrictAsync(Task<IReadOnlyList<MediaSourceInfo>> task, IndexSnapshot snapshot)
        => Restrict(await task.ConfigureAwait(false), snapshot);
}
