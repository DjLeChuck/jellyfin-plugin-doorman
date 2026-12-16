using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Jellyfin.Data.Enums;
using Jellyfin.Plugin.Doorman.Configuration;
using Jellyfin.Plugin.Doorman.Index;
using Jellyfin.Plugin.Doorman.Policy;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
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
            }

            return new List<BaseItem>();
        });
        var services = new ServiceCollection()
            .AddSingleton(_libraryManager)
            .AddSingleton(new Library().LinkedChildren())
            .BuildServiceProvider();
        _index = new RestrictionIndex(services, NullLogger<RestrictionIndex>.Instance, () => new PluginConfiguration(), _time);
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

    private void Advance(int seconds) => _time.Advance(TimeSpan.FromSeconds(seconds));
}
