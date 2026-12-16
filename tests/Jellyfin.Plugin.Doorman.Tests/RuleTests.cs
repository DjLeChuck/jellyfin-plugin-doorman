using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Xml;
using System.Xml.Serialization;
using Jellyfin.Plugin.Doorman.Configuration;
using Jellyfin.Plugin.Doorman.Policy;
using Jellyfin.Plugin.Doorman.Zones;
using Xunit;

namespace Jellyfin.Plugin.Doorman.Tests;

public class RuleTests
{
    private static readonly Guid _listed = Guid.NewGuid();
    private static readonly Guid _other = Guid.NewGuid();

    [Fact]
    public void NullArraysFromTheApiAreEmptied()
    {
        var configuration = JsonSerializer.Deserialize<PluginConfiguration>(
            """{"Zones":[null,{"Name":"vpn","Subnets":null}],"Rules":[null,{"Zones":null,"Users":null,"Libraries":null,"Tags":null,"VideoRanges":null}]}""")!;

        Assert.Empty(Assert.Single(configuration.Zones).Subnets);
        var rule = Assert.Single(configuration.Rules);
        Assert.Empty(rule.Zones);
        Assert.Empty(rule.Users);
        Assert.Empty(rule.Libraries);
        Assert.Empty(rule.Tags);
        Assert.Empty(rule.VideoRanges);
        Assert.Empty(new PluginConfiguration { Rules = null!, Zones = null! }.Rules);
    }

    [Theory]
    [InlineData(UserMode.AllExcept, false, true)]
    [InlineData(UserMode.Only, true, false)]
    public void RuleFollowsItsUserList(UserMode mode, bool appliesToListed, bool appliesToOther)
    {
        var rule = Rule(mode, _listed);

        Assert.Equal(appliesToListed, RuleSelector.Applies(rule, NetworkZone.Remote, _listed, UnknownUser.AllRules));
        Assert.Equal(appliesToOther, RuleSelector.Applies(rule, NetworkZone.Remote, _other, UnknownUser.AllRules));
    }

    [Theory]
    [InlineData(UserMode.AllExcept)]
    [InlineData(UserMode.Only)]
    public void AnonymousMediaRequestsGetEveryRuleOfTheZone(UserMode mode)
        => Assert.True(RuleSelector.Applies(Rule(mode, _listed), NetworkZone.Remote, null, UnknownUser.AllRules));

    [Fact]
    public void AnonymousImageRequestsOnlyGetRulesForEveryone()
    {
        Assert.False(RuleSelector.Applies(Rule(UserMode.AllExcept, _listed), NetworkZone.Remote, null, UnknownUser.RulesForEveryone));
        Assert.False(RuleSelector.Applies(Rule(UserMode.Only, _listed), NetworkZone.Remote, null, UnknownUser.RulesForEveryone));
        Assert.True(RuleSelector.Applies(Rule(UserMode.AllExcept), NetworkZone.Remote, null, UnknownUser.RulesForEveryone));
    }

    [Fact]
    public void DisabledRuleAndOtherZonesDoNotApply()
    {
        var rule = Rule(UserMode.AllExcept);
        Assert.False(RuleSelector.Applies(rule, NetworkZone.Lan, _other, UnknownUser.AllRules));

        rule.Enabled = false;
        Assert.False(RuleSelector.Applies(rule, NetworkZone.Remote, _other, UnknownUser.AllRules));
    }

    [Theory]
    [InlineData("100.101.102.103", "Tailscale")]
    [InlineData("::ffff:100.101.102.103", "Tailscale")]
    [InlineData("203.0.113.7", "Office")]
    [InlineData("fd00::1", "Office")]
    [InlineData("198.51.100.1", null)]
    public void FirstMatchingCustomZoneWins(string address, string? expected)
    {
        NetworkZone[] zones =
        [
            new() { Name = "Tailscale", Subnets = ["100.64.0.0/10"] },
            new() { Name = "Office", Subnets = ["not a subnet", "203.0.113.7", "fd00::/8", "100.64.0.0/10"] },
        ];

        Assert.Equal(expected, NetworkZoneResolver.MatchCustomZone(IPAddress.Parse(address), zones));
    }

    [Fact]
    public void ConfigurationMistakesAreReported()
    {
        var configuration = new PluginConfiguration
        {
            Zones = [new() { Name = "LAN", Subnets = ["10.0.0.0/33"] }],
            Rules = [new() { Name = "typo", Zones = ["Tailscal"] }],
        };

        var problems = RuleSelector.Validate(configuration);

        Assert.Equal(4, problems.Count);
        Assert.Empty(RuleSelector.Validate(new PluginConfiguration()));
    }

    [Fact]
    public void ZoneMistakesArePointedOut()
    {
        NetworkZone[] zones =
        [
            new() { Name = "VPN", Subnets = ["100.64.0.0/10", "203.0.113.7"] },
            new() { Name = "vpn", Subnets = ["300.1.1.1"] },
            new() { Name = "remote", Subnets = ["fd00::/8"] },
            new() { Name = " " },
        ];

        var issues = ZoneValidator.Validate(zones).Select(i => (i.Zone, i.Kind, i.Value));

        Assert.Equal(
            [(1, "DuplicateName", "vpn"), (1, "InvalidSubnet", "300.1.1.1"), (2, "ReservedName", "remote"), (3, "EmptyName", null), (3, "NoSubnet", null)],
            issues);
    }

    [Fact]
    public void ConfigurationSurvivesTheXmlRoundTrip()
    {
        var configuration = new PluginConfiguration();
        configuration.Zones = [new() { Name = "Tailscale", Subnets = ["100.64.0.0/10"] }];
        configuration.Rules[0].Users = [_listed];

        var loaded = RoundTrip(RoundTrip(configuration));

        var rule = Assert.Single(loaded.Rules);
        Assert.Equal(_listed, Assert.Single(rule.Users));
        Assert.Equal("Tailscale", Assert.Single(loaded.Zones).Name);

        configuration.Rules = [];
        Assert.Empty(RoundTrip(configuration).Rules);
    }

    private static PluginConfiguration RoundTrip(PluginConfiguration configuration)
    {
        var serializer = new XmlSerializer(typeof(PluginConfiguration));
        using var stream = new MemoryStream();
        serializer.Serialize(stream, configuration);
        stream.Position = 0;
        using var reader = XmlReader.Create(stream);
        return (PluginConfiguration)serializer.Deserialize(reader)!;
    }

    private static RestrictionRule Rule(UserMode mode, params Guid[] users)
        => new() { Zones = [NetworkZone.Remote], UserMode = mode, Users = users, MinWidth = 3800 };
}
