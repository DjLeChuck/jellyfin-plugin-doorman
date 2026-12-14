using System;
using System.Linq;
using System.Reflection;
using Jellyfin.Plugin.NetworkAccess.Index;
using Jellyfin.Plugin.NetworkAccess.Infrastructure;
using Jellyfin.Plugin.NetworkAccess.Policy;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Library;

namespace Jellyfin.Plugin.NetworkAccess.Interception;

// "My Media" is built from the folders in memory and never goes through the repository. The core also derives
// the scope of library-wide queries from it.
public class UserViewManagerInterceptor : InterceptingProxy<IUserViewManager>
{
    private AccessPolicy _policy = null!;

    public static IUserViewManager Wrap(IUserViewManager inner, AccessPolicy policy)
        => InterceptingProxy.Create<IUserViewManager, UserViewManagerInterceptor>(inner, p =>
        {
            p._policy = policy;
        });

    internal static Folder[] Restrict(Folder[] views, IndexSnapshot snapshot)
    {
        if (snapshot.HiddenItemIds.Count == 0)
        {
            return views;
        }

        // A view can stand for a library under an id of its own.
        return views
            .Where(f => !snapshot.HiddenItemIds.Contains(f.Id)
                && !(f is UserView view
                     && (snapshot.HiddenItemIds.Contains(view.DisplayParentId) || snapshot.HiddenItemIds.Contains(view.ParentId))))
            .ToArray();
    }

    protected override object? Intercept(MethodInfo method, object?[] args)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(args);

        var result = Forward(method, args);

        return method.Name == nameof(IUserViewManager.GetUserViews) && args is [UserViewQuery { User: { } user }]
            ? Restrict((Folder[])result!, _policy.Current(user.Id))
            : result;
    }
}
