using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Plugin.Doorman.Configuration;
using Jellyfin.Plugin.Doorman.Index;
using Jellyfin.Plugin.Doorman.Policy;
using Xunit;

namespace Jellyfin.Plugin.Doorman.Tests;

public sealed class TagRuleTests
{
    private readonly Guid _libraryA = Guid.NewGuid();
    private readonly Guid _libraryB = Guid.NewGuid();

    [Fact]
    public void TaggedVideosAreHiddenWhateverTheCaseAndPunctuationOfTheRule()
    {
        var tagged = Video(tags: ["adults only"]);
        var other = Video();

        var snapshot = Compute(Rule("Adults-Only!"), [tagged, other]);

        Assert.Equal([tagged.Id], snapshot.HiddenItemIds.AsEnumerable());
        Assert.Equal([tagged.Id], snapshot.SqlExcludedIds);
    }

    [Fact]
    public void AnyOfTheTagsIsEnough()
    {
        var first = Video(tags: ["kids"]);
        var second = Video(tags: ["horror"]);

        Assert.Equal(2, Compute(Rule("kids", "horror"), [first, second]).HiddenItemIds.Count);
    }

    [Fact]
    public void TagOnOneVersionReachesTheOthers()
    {
        var primary = Video();
        var alternate = Video(tags: ["horror"]) with { PrimaryVersionId = primary.Id };

        var snapshot = Compute(Rule("horror"), [primary, alternate]);

        Assert.Contains(primary.Id, snapshot.HiddenItemIds.AsEnumerable());
        Assert.Contains(primary.Id, snapshot.BlockedVersionIds.AsEnumerable());
    }

    [Fact]
    public void ExtraGetsTheTagsOfEveryVersionOfItsMovie()
    {
        var primary = Video();
        var alternate = Video(tags: ["horror"]) with { PrimaryVersionId = primary.Id };
        var trailer = Video() with { OwnerId = primary.Id };

        var snapshot = Compute(Rule("horror"), [primary, alternate, trailer]);

        Assert.Contains(trailer.Id, snapshot.HiddenItemIds.AsEnumerable());
    }

    [Fact]
    public void TaggedContainersAreHiddenEvenWhenEmptyParentsAreKept()
    {
        var series = new ContainerFacts(Guid.NewGuid(), Tags("horror"), []);
        var other = new ContainerFacts(Guid.NewGuid(), Tags("kids"), []);

        var snapshot = Compute(Rule("horror"), [], [series, other]);

        Assert.Equal([series.Id], snapshot.HiddenItemIds.AsEnumerable());
        Assert.Equal([series.Id], snapshot.SqlExcludedIds);
    }

    [Fact]
    public void RuleWithCriterionOnlyBlocksVersionsOfTaggedVideos()
    {
        var tagged = Video(width: 3840, tags: ["horror"]);
        var untagged = Video(width: 3840);
        var series = new ContainerFacts(Guid.NewGuid(), Tags("horror"), []);
        var rule = Rule("horror");
        rule.MinWidth = 3800;

        var snapshot = Compute(rule, [tagged, untagged], [series]);

        Assert.Equal([tagged.Id], snapshot.HiddenItemIds.AsEnumerable());
    }

    [Fact]
    public void LibrariesAndTagsNarrowTogetherAndTheLibraryStays()
    {
        var inside = Video(tags: ["horror"]) with { Libraries = [_libraryA] };
        var outside = Video(tags: ["horror"]) with { Libraries = [_libraryB] };
        var untagged = Video() with { Libraries = [_libraryA] };
        var series = new ContainerFacts(Guid.NewGuid(), Tags("horror"), [_libraryB]);
        var rule = Rule("horror");
        rule.Libraries = [_libraryA];

        var snapshot = Compute(rule, [inside, outside, untagged], [series]);

        Assert.Equal([inside.Id], snapshot.HiddenItemIds.AsEnumerable());
    }

    [Fact]
    public void RuleWithTagsAloneIsNotReportedAsBlockingNothing()
        => Assert.Empty(RuleSelector.Validate(new PluginConfiguration { Rules = [Rule("horror")] }));

    [Fact]
    public void TagsAreReadFromTheItemAndItsAncestorsOnly()
    {
        var series = Guid.NewGuid();
        var episode = Guid.NewGuid();
        var studio = Guid.NewGuid();
        var values = new[]
        {
            Value(series, ItemValueType.Tags, "horror"),
            Value(episode, ItemValueType.Tags, "kids"),
            Value(studio, ItemValueType.Studios, "horror"),
            Value(Guid.NewGuid(), ItemValueType.Tags, "unrelated"),
        };
        var ancestors = new[] { new AncestorId { ItemId = episode, ParentItemId = series, Item = null!, ParentItem = null! } };

        var tags = ItemTags.Read(values.AsQueryable(), ancestors.AsQueryable(), ["horror", "kids"]);

        Assert.Equal(new[] { series, episode }.Order(), tags.Keys.Order());
        Assert.Equal(["horror"], tags[series]);
        Assert.Equal(["horror", "kids"], tags[episode].Order());
    }

    private static HashSet<string> Tags(params string[] tags) => new(tags, StringComparer.Ordinal);

    private static VideoFacts Video(int width = 1920, string[]? tags = null)
        => new(Guid.NewGuid(), null, Guid.Empty, width, 0, Guid.Empty, Guid.Empty, false) { Tags = Tags(tags ?? []) };

    private static RestrictionRule Rule(params string[] tags) => new() { Zones = [NetworkZone.Remote], Tags = tags };

    private static IndexSnapshot Compute(RestrictionRule rule, VideoFacts[] videos, ContainerFacts[]? containers = null)
        => RestrictionIndex.Compute(videos, new Dictionary<Guid, IReadOnlyList<Guid>>(), [rule], hideEmptyParents: false, containers: containers);

    private static ItemValueMap Value(Guid item, ItemValueType type, string value) => new()
    {
        ItemId = item,
        ItemValueId = Guid.NewGuid(),
        Item = null!,
        ItemValue = new ItemValue { ItemValueId = Guid.NewGuid(), Type = type, Value = value, CleanValue = value },
    };
}
