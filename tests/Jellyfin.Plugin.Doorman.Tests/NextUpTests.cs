using System;
using System.Collections.Generic;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Plugin.Doorman.Interception;
using MediaBrowser.Controller.Dto;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.TV;
using MediaBrowser.Model.Querying;
using NSubstitute;
using Xunit;

namespace Jellyfin.Plugin.Doorman.Tests;

public sealed class NextUpTests : IDisposable
{
    private readonly Library _library = new();
    private readonly Index.RestrictionIndex _index;

    public NextUpTests()
    {
        _index = _library.Index();
    }

    public void Dispose() => _index.Dispose();

    [Fact]
    public void BlockedVersionIsListedAsItsPrimary()
    {
        // As with "Bluray" and "Remux" names: the 1080p version is the primary, the 4K one was being watched.
        var listed = NextUp(remote: true, _library.LocalPairAlt4K, _library.HdOnly);

        Assert.Equal(new BaseItem[] { _library.LocalPair4K, _library.HdOnly }, listed);
    }

    [Fact]
    public void AllowedVersionIsKept()
        => Assert.Equal(new BaseItem[] { _library.MergedAlt1080 }, NextUp(remote: true, _library.MergedAlt1080));

    [Fact]
    public void NothingChangesOnTheLan()
        => Assert.Equal(new BaseItem[] { _library.LocalPairAlt4K }, NextUp(remote: false, _library.LocalPairAlt4K));

    private IReadOnlyList<BaseItem> NextUp(bool remote, params BaseItem[] items)
    {
        var inner = Substitute.For<ITVSeriesManager>();
        inner.GetNextUp(default!, default!).ReturnsForAnyArgs(new QueryResult<BaseItem>(items));
        var manager = TvSeriesManagerInterceptor.Wrap(
            inner,
            remote ? Requests.Remote(_index) : Requests.Local(_index),
            id => id == _library.LocalPair4K.Id ? _library.LocalPair4K : null);

        return manager.GetNextUp(new NextUpQuery { User = new User("test", "auth", "reset") }, new DtoOptions(false)).Items;
    }
}
