using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Jellyfin.Plugin.NetworkAccess.Index;
using Jellyfin.Plugin.NetworkAccess.Infrastructure;
using Jellyfin.Plugin.NetworkAccess.Zones;
using MediaBrowser.Common.Extensions;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Dto;

namespace Jellyfin.Plugin.NetworkAccess.Interception;

public class MediaSourceManagerInterceptor : InterceptingProxy<IMediaSourceManager>
{
    private NetworkZoneResolver _zone = null!;
    private RemoteVersionIndex _index = null!;

    public static IMediaSourceManager Wrap(IMediaSourceManager inner, NetworkZoneResolver zone, RemoteVersionIndex index)
        => InterceptingProxy.Create<IMediaSourceManager, MediaSourceManagerInterceptor>(inner, p =>
        {
            p._zone = zone;
            p._index = index;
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

        switch (method.Name)
        {
            case nameof(IMediaSourceManager.GetStaticMediaSources) when _zone.IsRestrictedRequest():
                return Restrict((IReadOnlyList<MediaSourceInfo>)Forward(method, args)!, _index.Current);

            case nameof(IMediaSourceManager.GetPlaybackMediaSources) when _zone.IsRestrictedRequest():
                return RestrictAsync((Task<IReadOnlyList<MediaSourceInfo>>)Forward(method, args)!, _index.Current);

            // An explicit request for a blocked source fails, like in the guard filter.
            case nameof(IMediaSourceManager.GetMediaSource)
                when args.Length > 1 && args[1] is string mediaSourceId
                     && _zone.IsRestrictedRequest()
                     && _index.Current.IsBlockedVersion(mediaSourceId):
                return Task.FromException<MediaSourceInfo>(new ResourceNotFoundException("Media source not available outside the local network."));

            default:
                return Forward(method, args);
        }
    }

    private static async Task<IReadOnlyList<MediaSourceInfo>> RestrictAsync(Task<IReadOnlyList<MediaSourceInfo>> task, IndexSnapshot snapshot)
        => Restrict(await task.ConfigureAwait(false), snapshot);
}
