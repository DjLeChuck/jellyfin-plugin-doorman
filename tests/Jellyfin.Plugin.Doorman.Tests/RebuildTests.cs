using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Jellyfin.Data.Enums;
using Jellyfin.Database.Implementations;
using Jellyfin.Plugin.Doorman.Configuration;
using Jellyfin.Plugin.Doorman.Index;
using Jellyfin.Plugin.Doorman.Policy;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Jellyfin.Plugin.Doorman.Tests;

// When the index is built: once for concurrent requests, and after library changes.
public sealed class RebuildTests : IDisposable
{
    private readonly FakeTime _time = new();
    private readonly ManualResetEventSlim _release = new(true);
    private readonly ILibraryManager _libraryManager = Substitute.For<ILibraryManager>();
    private readonly RestrictionIndex _index;
    private PluginConfiguration _configuration = new();
    private bool _fail;
    private int _builds;

    public RebuildTests()
    {
        _libraryManager.GetItemList(Arg.Any<InternalItemsQuery>()).Returns(call =>
        {
            // One video query per build.
            if (!call.Arg<InternalItemsQuery>().IncludeItemTypes.Contains(BaseItemKind.BoxSet))
            {
                Interlocked.Increment(ref _builds);
                _release.Wait();
                if (_fail)
                {
                    throw new InvalidOperationException("broken library");
                }
            }

            return new List<BaseItem>();
        });
        var services = new ServiceCollection()
            .AddSingleton(_libraryManager)
            .AddSingleton<IDbContextFactory<JellyfinDbContext>>(_ => new Library().Database())
            .BuildServiceProvider();
        _index = new RestrictionIndex(services, NullLogger<RestrictionIndex>.Instance, () => _configuration, _time);
    }

    public void Dispose()
    {
        _index.Dispose();
        _release.Dispose();
    }

    [Fact]
    public void ConcurrentFirstRequestsShareOneBuild()
    {
        _release.Reset();
        var threads = Enumerable.Range(0, 8)
            .Select(_ => new Thread(() => _index.SnapshotFor(NetworkZone.Remote, null, UnknownUser.AllRules)))
            .ToList();
        threads.ForEach(t => t.Start());

        // Time for every thread to reach the build.
        Thread.Sleep(200);
        _release.Set();
        threads.ForEach(t => t.Join());

        Assert.Equal(1, _builds);
    }

    // The decorators recognize an exclusion list by reference.
    [Fact]
    public void ConcurrentRequestsOfAProfileShareOneSnapshot()
    {
        using var index = new Library().Index();
        var snapshots = new IndexSnapshot[8];
        using var start = new Barrier(snapshots.Length);
        var threads = Enumerable.Range(0, snapshots.Length)
            .Select(i => new Thread(() =>
            {
                start.SignalAndWait();
                snapshots[i] = index.SnapshotFor(NetworkZone.Remote, Guid.NewGuid(), UnknownUser.AllRules);
            }))
            .ToList();
        threads.ForEach(t => t.Start());
        threads.ForEach(t => t.Join());

        Assert.All(snapshots, s => Assert.Same(snapshots[0], s));
    }

    [Fact]
    public void ZoneWithoutRuleDoesNotWaitForTheIndex()
    {
        Assert.Same(IndexSnapshot.Empty, _index.SnapshotFor(NetworkZone.Lan, null, UnknownUser.AllRules));
        Assert.Equal(0, _builds);
    }

    [Fact]
    public void RebuildWaitsForChangesToSettle()
    {
        _index.ScheduleRebuild();
        Advance(20);
        _index.ScheduleRebuild();
        Advance(29);
        Assert.Equal(0, _builds);

        Advance(1);
        Assert.Equal(1, _builds);
    }

    [Fact]
    public void ContinuousChangesDoNotPostponeTheRebuildForever()
    {
        // Twice, to check that the maximum delay starts again after a rebuild.
        for (var rebuilds = 1; rebuilds <= 2; rebuilds++)
        {
            for (var change = 0; change < 12; change++)
            {
                _index.ScheduleRebuild();
                Advance(10);
            }

            Assert.Equal(rebuilds, _builds);
        }
    }

    [Fact]
    public void LibraryChangeDoesNotDelayAnImmediateRebuild()
    {
        _index.RebuildSoon();
        _index.ScheduleRebuild();
        Advance(0);
        Assert.Equal(1, _builds);

        // Later changes are debounced again.
        _index.ScheduleRebuild();
        Advance(30);
        Assert.Equal(2, _builds);
    }

    // A scan ends with a rebuild of its own: the one its changes scheduled would only repeat it.
    [Fact]
    public void ABuildReplacesTheRebuildScheduledBeforeIt()
    {
        _index.ScheduleRebuild();
        _index.Rebuild();
        Advance(3600);

        Assert.Equal(1, _builds);
    }

    [Fact]
    public void AChangeDuringABuildIsStillRebuilt()
    {
        _release.Reset();
        var build = new Thread(() => _index.Rebuild());
        build.Start();
        Assert.True(SpinWait.SpinUntil(() => Volatile.Read(ref _builds) == 1, TimeSpan.FromSeconds(5)));
        _index.ScheduleRebuild();
        _release.Set();
        build.Join();

        Advance(30);

        Assert.Equal(2, _builds);
    }

    [Theory]
    [InlineData(NetworkZone.Lan, true, true, true)]
    [InlineData(NetworkZone.Lan, true, false, false)]
    [InlineData(NetworkZone.Lan, false, true, false)]
    [InlineData(NetworkZone.Remote, true, true, false)]
    public void OnlyALanAdministratorGetsInWithoutAnIndex(string zone, bool signedIn, bool administrator, bool allowed)
    {
        _fail = true;
        _configuration = new() { Rules = [new RestrictionRule { Zones = [NetworkZone.Lan, NetworkZone.Remote], MinWidth = 1 }] };
        var policy = Requests.Policy(_index, zone, signedIn ? Guid.NewGuid() : null, administrator);

        if (allowed)
        {
            Assert.Same(IndexSnapshot.Empty, policy.Current());
        }
        else
        {
            Assert.Throws<IndexUnavailableException>(() => policy.Current());
        }
    }

    [Fact]
    public void FailedBuildIsNotRetriedByEveryRequest()
    {
        _fail = true;
        Assert.Throws<IndexUnavailableException>(Request);
        Assert.Throws<IndexUnavailableException>(Request);
        Assert.Equal(1, _builds);
        Assert.Equal("broken library", _index.LastError);

        _fail = false;
        Advance(10);
        Request();
        Assert.Equal(2, _builds);
        Assert.Null(_index.LastError);
    }

    [Fact]
    public void FailedRebuildKeepsThePreviousIndexAndReportsIt()
    {
        Request();
        _fail = true;

        _index.RebuildSoon();
        Advance(0);

        Assert.Equal("broken library", _index.LastError);
        Request();
        Assert.Equal(2, _builds);
    }

    private void Request() => _index.SnapshotFor(NetworkZone.Remote, null, UnknownUser.AllRules);

    private void Advance(int seconds) => _time.Advance(TimeSpan.FromSeconds(seconds));
}
