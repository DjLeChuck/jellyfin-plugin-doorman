using System;
using System.Linq;
using System.Reflection;
using Jellyfin.Plugin.Doorman.Index;
using Jellyfin.Plugin.Doorman.Infrastructure;
using Jellyfin.Plugin.Doorman.Policy;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.TV;
using MediaBrowser.Model.Querying;

namespace Jellyfin.Plugin.Doorman.Interception;

// Next up lists the next episode in the version the user has been watching, chosen from the episode itself and
// not through a query or the media source manager: a blocked one can come out of it.
public class TvSeriesManagerInterceptor : InterceptingProxy<ITVSeriesManager>
{
    private AccessPolicy _policy = null!;
    private Func<Guid, BaseItem?> _findItem = null!;

    public static ITVSeriesManager Wrap(ITVSeriesManager inner, AccessPolicy policy, Func<Guid, BaseItem?> findItem)
        => InterceptingProxy.Create<ITVSeriesManager, TvSeriesManagerInterceptor>(inner, p =>
        {
            p._policy = policy;
            p._findItem = findItem;
        });

    // One item for one item, so that paging and the total stay right. The primary version is what the core lists
    // without a preference, and what every other list shows.
    internal BaseItem[] Restrict(System.Collections.Generic.IReadOnlyList<BaseItem> items, IndexSnapshot snapshot)
        => items.Select(item => item is Video { PrimaryVersionId: { } primaryId } && snapshot.BlockedVersionIds.Contains(item.Id)
                ? _findItem(primaryId) ?? item
                : item)
            .ToArray();

    protected override object? Intercept(MethodInfo method, object?[] args)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(args);

        var result = Forward(method, args);

        if (method.Name == nameof(ITVSeriesManager.GetNextUp)
            && args is [NextUpQuery { User: { } user }, ..]
            && result is QueryResult<BaseItem> nextUp)
        {
            nextUp.Items = Restrict(nextUp.Items, _policy.Current(user.Id));
        }

        return result;
    }
}
