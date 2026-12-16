using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Database.Implementations;
using Jellyfin.Plugin.Doorman.Configuration;
using Jellyfin.Plugin.Doorman.Index;
using Jellyfin.Plugin.Doorman.Interception;
using Jellyfin.Plugin.Doorman.Policy;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Library;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Jellyfin.Plugin.Doorman.Tests;

public sealed class LibraryRuleTests : IDisposable
{
    private readonly Library _library = new();
    private readonly Guid _private = Guid.NewGuid();
    private readonly Guid _privateFolder = Guid.NewGuid();
    private readonly List<RestrictionIndex> _indexes = [];

    public void Dispose() => _indexes.ForEach(i => i.Dispose());

    [Fact]
    public void RuleWithoutCriterionHidesTheWholeLibrary()
    {
        var snapshot = Snapshot(Rule(), _library.HdOnly, _library.Unknown);

        Assert.Equal(
            new[] { _private, _privateFolder, _library.HdOnly.Id, _library.Unknown.Id }.Order(),
            snapshot.HiddenItemIds.Order());
        Assert.Equal(snapshot.HiddenItemIds.Order(), snapshot.SqlExcludedIds.Order());
    }

    [Fact]
    public void RuleWithCriterionOnlyBlocksVersionsOfTheLibrary()
    {
        var rule = Rule();
        rule.MinWidth = 3800;

        var snapshot = Snapshot(rule, _library.HdOnly, _library.UhdOnly);

        Assert.Equal([_library.UhdOnly.Id], snapshot.HiddenItemIds.AsEnumerable());
    }

    [Fact]
    public void UnknownLibraryIsReportedAndBlocksNothing()
    {
        var rule = Rule();
        rule.Libraries = [Guid.NewGuid()];

        Assert.Empty(Snapshot(rule, _library.HdOnly).HiddenItemIds.AsEnumerable());
        Assert.Empty(RuleSelector.Validate(new PluginConfiguration { Rules = [rule] }));
    }

    [Fact]
    public void HiddenLibraryLeavesMyMedia()
    {
        var views = Substitute.For<IUserViewManager>();
        var other = new CollectionFolder { Id = Guid.NewGuid() };
        Folder[] all =
        [
            new CollectionFolder { Id = _private },
            new UserView { Id = Guid.NewGuid(), DisplayParentId = _private },
            other,
        ];
        views.GetUserViews(default!).ReturnsForAnyArgs(all);
        var query = new UserViewQuery { User = new("test", "auth", "reset") };

        var remote = UserViewManagerInterceptor.Wrap(views, Requests.Remote(Index(Rule(), _library.HdOnly)));
        var local = UserViewManagerInterceptor.Wrap(views, Requests.Local(Index(Rule(), _library.HdOnly)));

        Assert.Same(other, Assert.Single(remote.GetUserViews(query)));
        Assert.Equal(all.Length, local.GetUserViews(query).Length);
    }

    private RestrictionRule Rule() => new() { Zones = [NetworkZone.Remote], Libraries = [_private] };

    private IndexSnapshot Snapshot(RestrictionRule rule, params Video[] content)
        => Index(rule, content).SnapshotFor(NetworkZone.Remote, Guid.NewGuid(), UnknownUser.AllRules);

    private RestrictionIndex Index(RestrictionRule rule, params Video[] content)
    {
        var libraryManager = _library.LibraryManager();
        libraryManager.GetItemById(_private).Returns(new CollectionFolder { Id = _private, PhysicalFolderIds = [_privateFolder] });
        libraryManager.GetItemIds(Arg.Is<InternalItemsQuery>(q => q.TopParentIds.Contains(_privateFolder)))
            .Returns(content.Select(v => v.Id).ToList());
        var services = new ServiceCollection()
            .AddSingleton(libraryManager)
            .AddSingleton<IDbContextFactory<JellyfinDbContext>>(_ => _library.Database())
            .BuildServiceProvider();
        var index = new RestrictionIndex(services, NullLogger<RestrictionIndex>.Instance, () => new PluginConfiguration { Rules = [rule] });
        _indexes.Add(index);
        return index;
    }
}
