using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Plugin.NetworkAccess.Index;
using Jellyfin.Plugin.NetworkAccess.Infrastructure;
using Jellyfin.Plugin.NetworkAccess.Interception;
using Jellyfin.Plugin.NetworkAccess.Policy;
using MediaBrowser.Common.Extensions;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Persistence;
using MediaBrowser.Model.Dto;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Jellyfin.Plugin.NetworkAccess.Tests;

public sealed class InterceptorTests : IDisposable
{
    private readonly Library _library = new();
    private readonly RestrictionIndex _index;
    private readonly User _user = new("test", "auth", "reset");

    public InterceptorTests()
    {
        _index = _library.Index();
    }

    private Guid[] Excluded => _library.Snapshot.SqlExcludedIds;

    public void Dispose() => _index.Dispose();

    [Fact]
    public void RemoteUserQueryGetsTheExclusionList()
    {
        var query = new InternalItemsQuery { User = _user };

        Repository(Requests.Remote(_index)).GetItemList(query);

        Assert.Equal(Excluded.Order(), query.ExcludeItemIds.Order());
    }

    [Fact]
    public void ExistingExclusionsAreKeptOnce()
    {
        var query = new InternalItemsQuery { User = _user, ExcludeItemIds = [_library.HdOnly.Id] };
        var repository = Repository(Requests.Remote(_index));

        repository.GetItemIdsList(query);
        repository.GetItemIdsList(query);

        Assert.Contains(_library.HdOnly.Id, query.ExcludeItemIds);
        Assert.Equal(Excluded.Length + 1, query.ExcludeItemIds.Length);
    }

    [Fact]
    public void QueriesWithoutUserOrFromTheLanAreUntouched()
    {
        var withoutUser = new InternalItemsQuery();
        Repository(Requests.Remote(_index)).GetItemList(withoutUser);
        var local = new InternalItemsQuery { User = _user };
        Repository(Requests.Local(_index)).GetItemList(local);

        Assert.Empty(withoutUser.ExcludeItemIds);
        Assert.Empty(local.ExcludeItemIds);
    }

    [Fact]
    public void OriginalExceptionsArePropagated()
    {
        var inner = Substitute.For<IItemRepository>();
        inner.GetItemList(Arg.Any<InternalItemsQuery>()).Throws(new InvalidOperationException("boom"));
        var repository = ItemRepositoryInterceptor.Wrap(inner, Requests.Remote(_index));

        var exception = Assert.Throws<InvalidOperationException>(() => repository.GetItemList(new InternalItemsQuery()));

        Assert.Equal("boom", exception.Message);
    }

    [Fact]
    public void HelperQueriesAreFiltered()
    {
        var helpers = Helpers();
        var query = new InternalItemsQuery { User = _user };
        var expected = new[] { _library.HdOnly.Id, _library.Episode4.Id };

        Assert.Equal(expected, helpers.ApplyAccessFiltering(null!, Entities(), query).Select(e => e.Id));
        Assert.Equal(expected, helpers.GetAccessFilteredLeafItemsQuery(null!, _user).Select(e => e.Id));
        Assert.Equal(4, helpers.ApplyOrder(Entities(), query, null!).Count());
        Assert.Equal(4, helpers.ApplyAccessFiltering(null!, Entities(), new InternalItemsQuery()).Count());
    }

    [Fact]
    public void PredicateIsNotAddedTwiceInAChain()
    {
        var helpers = Helpers();
        var query = new InternalItemsQuery { User = _user };

        var once = helpers.ApplyAccessFiltering(null!, Entities(), query);
        var twice = helpers.ApplyAccessFiltering(null!, once.Where(e => e.Id != Guid.Empty), query);

        Assert.Equal(CountWhere(once.Expression) + 1, CountWhere(twice.Expression));
    }

    [Fact]
    public void LargeListsUseASingleSqlParameter()
    {
        var large = new IndexSnapshot([], [], Enumerable.Range(0, 1000).Select(_ => Guid.NewGuid()));

        var small = ItemQueryHelpersInterceptor.Restrict(Entities(), _library.Snapshot).Expression.ToString();
        var big = ItemQueryHelpersInterceptor.Restrict(Entities(), large).Expression.ToString();

        Assert.DoesNotContain("Parameter", small, StringComparison.Ordinal);
        Assert.Contains("Parameter", big, StringComparison.Ordinal);
    }

    [Fact]
    public async Task BlockedSourcesAreNotListedNorServed()
    {
        var movie = _library.MergedPrimary4K;
        var sources = Sources(Requests.Remote(_index));
        var hdId = _library.MergedAlt1080.Id.ToString("N");

        Assert.Equal(hdId, Assert.Single(sources.GetStaticMediaSources(movie, true)).Id);
        Assert.Equal(hdId, Assert.Single(await sources.GetPlaybackMediaSources(movie, _user, false, false, CancellationToken.None)).Id);
        await Assert.ThrowsAsync<ResourceNotFoundException>(() => sources.GetMediaSource(movie, movie.Id.ToString("N"), null!, false, CancellationToken.None));
        Assert.Equal(hdId, (await sources.GetMediaSource(movie, hdId, null!, false, CancellationToken.None)).Id);
    }

    [Fact]
    public void EverySourceStaysOnTheLan()
        => Assert.Equal(2, Sources(Requests.Local(_index)).GetStaticMediaSources(_library.MergedPrimary4K, true).Count);

    [Fact]
    public void InterceptedMethodsStillExist()
        => Assert.Empty(InterceptingProxy.FindMissingMethods<IItemQueryHelpers>([.. ItemQueryHelpersInterceptor.FilteredMethods]));

    private static int CountWhere(Expression expression)
        => expression is MethodCallExpression call
            ? (call.Method.Name == "Where" ? 1 : 0) + call.Arguments.Sum(CountWhere)
            : 0;

    private IQueryable<BaseItemEntity> Entities()
        => new[] { _library.UhdOnly, _library.HdOnly, _library.Episode1, _library.Episode4 }
            .Select(v => new BaseItemEntity { Id = v.Id, Type = "Video" })
            .ToList()
            .AsQueryable();

    private static IItemRepository Repository(AccessPolicy policy)
        => ItemRepositoryInterceptor.Wrap(Substitute.For<IItemRepository>(), policy);

    private IItemQueryHelpers Helpers()
    {
        var inner = Substitute.For<IItemQueryHelpers>();
        inner.ApplyAccessFiltering(default!, default!, default!).ReturnsForAnyArgs(c => c.ArgAt<IQueryable<BaseItemEntity>>(1));
        inner.ApplyOrder(default!, default!, default!).ReturnsForAnyArgs(c => c.ArgAt<IQueryable<BaseItemEntity>>(0));
        inner.GetAccessFilteredLeafItemsQuery(default!, default!, default).ReturnsForAnyArgs(_ => Entities());
        return ItemQueryHelpersInterceptor.Wrap(inner, Requests.Remote(_index));
    }

    private IMediaSourceManager Sources(AccessPolicy policy)
    {
        IReadOnlyList<MediaSourceInfo> list =
        [
            new() { Id = _library.MergedPrimary4K.Id.ToString("N") },
            new() { Id = _library.MergedAlt1080.Id.ToString("N") },
        ];
        var inner = Substitute.For<IMediaSourceManager>();
        inner.GetStaticMediaSources(default!, default, default).ReturnsForAnyArgs(list);
        inner.GetPlaybackMediaSources(default!, default!, default, default, default).ReturnsForAnyArgs(Task.FromResult(list));
        inner.GetMediaSource(default!, default!, default!, default, default)
            .ReturnsForAnyArgs(c => Task.FromResult(list.First(s => s.Id == c.ArgAt<string>(1))));
        return MediaSourceManagerInterceptor.Wrap(inner, policy);
    }
}
