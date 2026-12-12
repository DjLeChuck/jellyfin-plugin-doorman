using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

// Signatures copied from Jellyfin v12.4, nullability included, so the harness runs without NuGet.
// This is not a substitute for a run against a real server.
namespace Jellyfin.Data.Enums
{
    public enum MediaType { Unknown = 0, Video = 1, Audio = 2, Photo = 3, Book = 4 }
    public enum BaseItemKind { AggregateFolder, Audio, AudioBook, BasePluginFolder, Book, BoxSet, Episode, Folder, Movie, Season, Series, Video }
}

namespace Microsoft.EntityFrameworkCore
{
    public static class EF { public static T Parameter<T>(T argument) => argument; }
}

namespace Jellyfin.Database.Implementations
{
    public class JellyfinDbContext { }
}

namespace Jellyfin.Database.Implementations.Entities
{
    public class User { public Guid Id { get; set; } }
    public class BaseItemEntity { public required Guid Id { get; set; } }
}

namespace MediaBrowser.Model.Serialization { public interface IXmlSerializer { } }
namespace MediaBrowser.Model.Plugins { public class BasePluginConfiguration { } }
namespace MediaBrowser.Model.Dto
{
#nullable disable
    public class MediaSourceInfo { public string Id { get; set; } }
#nullable restore
}

namespace MediaBrowser.Common.Configuration { public interface IApplicationPaths { } }
namespace MediaBrowser.Common.Net { public interface INetworkManager { bool IsInLocalNetwork(string address); bool IsInLocalNetwork(IPAddress address); } }
namespace MediaBrowser.Common.Extensions
{
    public static class HttpContextExtensions { public static IPAddress GetNormalizedRemoteIP(this HttpContext context) => context.Connection.RemoteIpAddress ?? IPAddress.Loopback; }
    public class ResourceNotFoundException : Exception { public ResourceNotFoundException() { } public ResourceNotFoundException(string? message) : base(message) { } public ResourceNotFoundException(string message, Exception innerException) : base(message, innerException) { } }
}

namespace MediaBrowser.Common.Plugins
{
    public abstract class BasePlugin
    {
        public abstract string Name { get; }
        public virtual string Description => string.Empty;
        public virtual Guid Id { get; private set; }
    }
    public abstract class BasePlugin<TConfigurationType> : BasePlugin
        where TConfigurationType : MediaBrowser.Model.Plugins.BasePluginConfiguration
    {
        protected BasePlugin(MediaBrowser.Common.Configuration.IApplicationPaths applicationPaths, MediaBrowser.Model.Serialization.IXmlSerializer xmlSerializer) { }
        public TConfigurationType Configuration { get; } = default!;
    }
}

namespace MediaBrowser.Controller { public interface IServerApplicationHost { } }

namespace MediaBrowser.Controller.Plugins
{
    public interface IPluginServiceRegistrator { void RegisterServices(Microsoft.Extensions.DependencyInjection.IServiceCollection serviceCollection, IServerApplicationHost applicationHost); }
}

namespace MediaBrowser.Controller.Dto
{
    public class DtoOptions { public DtoOptions() { } public DtoOptions(bool allFields) { } }
}

namespace MediaBrowser.Controller.Entities
{
#nullable disable
    public abstract class BaseItem
    {
        public Guid Id { get; set; }
        public Guid ParentId { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public static MediaBrowser.Controller.Persistence.IItemRepository ItemRepository { get; set; }
        public static MediaBrowser.Controller.Library.IMediaSourceManager MediaSourceManager { get; set; }
    }
    public class Video : BaseItem
    {
        public Guid? PrimaryVersionId { get; set; }

        public Guid? OwnerId { get; set; }
    }
    public class BoxSet : BaseItem { }
#nullable restore

    public class InternalItemsQuery
    {
        public bool Recursive { get; set; }
        public Jellyfin.Database.Implementations.Entities.User? User { get; set; }
        public bool? IsFolder { get; set; }
        public Jellyfin.Data.Enums.MediaType[] MediaTypes { get; set; } = [];
        public Guid[] ExcludeItemIds { get; set; } = [];
        public bool? IsVirtualItem { get; set; }
        public MediaBrowser.Controller.Dto.DtoOptions DtoOptions { get; set; } = new();
        public bool IncludeAlternateVersions { get; set; }
        public bool IncludeOwnedItems { get; set; }
        public bool GroupByPresentationUniqueKey { get; set; } = true;
        public Jellyfin.Data.Enums.BaseItemKind[] IncludeItemTypes { get; set; } = [];
    }
}

namespace MediaBrowser.Controller.Entities.TV
{
    public class Episode : MediaBrowser.Controller.Entities.Video { public Guid SeasonId { get; set; } public Guid SeriesId { get; set; } }
}

namespace MediaBrowser.Controller.Library
{
    using MediaBrowser.Controller.Entities;
    using MediaBrowser.Model.Dto;
    using Jellyfin.Database.Implementations.Entities;

    public class ItemChangeEventArgs { public BaseItem Item { get; set; } = default!; }

    public interface ILibraryManager
    {
        event EventHandler<ItemChangeEventArgs>? ItemAdded;
        event EventHandler<ItemChangeEventArgs>? ItemUpdated;
        event EventHandler<ItemChangeEventArgs>? ItemRemoved;
        IReadOnlyList<BaseItem> GetItemList(InternalItemsQuery query);
    }

#nullable disable
    public interface IMediaSourceManager
    {
        Task<IReadOnlyList<MediaSourceInfo>> GetPlaybackMediaSources(BaseItem item, User user, bool allowMediaProbe, bool enablePathSubstitution, CancellationToken cancellationToken);
        IReadOnlyList<MediaSourceInfo> GetStaticMediaSources(BaseItem item, bool enablePathSubstitution, User user = null);
        Task<MediaSourceInfo> GetMediaSource(BaseItem item, string mediaSourceId, string liveStreamId, bool enablePathSubstitution, CancellationToken cancellationToken);
    }
#nullable restore

    public interface ILibraryPostScanTask { Task Run(IProgress<double> progress, CancellationToken cancellationToken); }
}

namespace MediaBrowser.Controller.Persistence
{
    using Jellyfin.Database.Implementations;
    using Jellyfin.Database.Implementations.Entities;
    using MediaBrowser.Controller.Entities;

    public interface IItemRepository
    {
        IReadOnlyList<BaseItem> GetItemList(InternalItemsQuery filter);
        IReadOnlyList<Guid> GetItemIdsList(InternalItemsQuery filter);
    }

    public interface ILinkedChildrenService
    {
        IReadOnlyList<Guid> GetLinkedChildrenIds(Guid parentId, int? childType = null);
    }

    public interface IItemQueryHelpers
    {
        IQueryable<BaseItemEntity> TranslateQuery(IQueryable<BaseItemEntity> baseQuery, JellyfinDbContext context, InternalItemsQuery filter);
        IQueryable<BaseItemEntity> PrepareItemQuery(JellyfinDbContext context, InternalItemsQuery filter);
        IQueryable<BaseItemEntity> ApplyAccessFiltering(JellyfinDbContext context, IQueryable<BaseItemEntity> baseQuery, InternalItemsQuery filter);
        IQueryable<BaseItemEntity> ApplyNavigations(IQueryable<BaseItemEntity> dbQuery, InternalItemsQuery filter);
        IQueryable<BaseItemEntity> ApplyOrder(IQueryable<BaseItemEntity> query, InternalItemsQuery filter, JellyfinDbContext context);
        IQueryable<BaseItemEntity> BuildAccessFilteredDescendantsQuery(JellyfinDbContext context, InternalItemsQuery filter, Guid ancestorId);
        IQueryable<BaseItemEntity> GetAccessFilteredLeafItemsQuery(JellyfinDbContext context, User user, bool includeOwnedItems = false);
        Expression<Func<BaseItemEntity, bool>> BuildHasDescendantFilter(JellyfinDbContext context, IQueryable<BaseItemEntity> descendants);
        BaseItem? DeserializeBaseItem(BaseItemEntity entity, bool skipDeserialization = false);
        void PrepareFilterQuery(InternalItemsQuery query);
    }
}
