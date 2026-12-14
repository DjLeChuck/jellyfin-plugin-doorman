using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Plugin.NetworkAccess.Configuration;
using Jellyfin.Plugin.NetworkAccess.Zones;

namespace Jellyfin.Plugin.NetworkAccess.Policy;

// What applies to a request that carries no user. Jellyfin serves streams and images anonymously.
public enum UnknownUser
{
    // Media bytes: every rule of the zone. Otherwise dropping the token would escape a rule with exceptions.
    AllRules,

    // Images: only the rules without exceptions. The web client requests images without a token, so anything
    // stricter would break the posters of users who are allowed to see them.
    RulesForEveryone,
}

public static class RuleSelector
{
    public static bool Applies(RestrictionRule rule, string zone, Guid? userId, UnknownUser unknownUser)
    {
        ArgumentNullException.ThrowIfNull(rule);

        if (!rule.Enabled || !rule.Zones.Contains(zone, StringComparer.OrdinalIgnoreCase))
        {
            return false;
        }

        if (userId is { } user)
        {
            var listed = rule.Users.Contains(user);
            return rule.UserMode == UserMode.Only ? listed : !listed;
        }

        return unknownUser == UnknownUser.AllRules || (rule.UserMode == UserMode.AllExcept && rule.Users.Length == 0);
    }

    // Configuration mistakes that would silently leave something open.
    public static IReadOnlyList<string> Validate(PluginConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var problems = new List<string>();
        var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { NetworkZone.Lan, NetworkZone.Remote };
        foreach (var zone in configuration.Zones)
        {
            if (string.IsNullOrWhiteSpace(zone.Name) || !known.Add(zone.Name))
            {
                problems.Add($"zone '{zone.Name}' has an empty, reserved or duplicate name");
            }

            problems.AddRange(zone.Subnets
                .Where(s => !NetworkZoneResolver.TryParseSubnet(s, out _))
                .Select(s => $"zone '{zone.Name}': invalid subnet '{s}', ignored"));
        }

        foreach (var rule in configuration.Rules.Where(r => r.Enabled))
        {
            problems.AddRange(rule.Zones.Where(z => !known.Contains(z)).Select(z => $"rule '{rule.Name}': unknown zone '{z}'"));
            if (rule.Zones.Length == 0)
            {
                problems.Add($"rule '{rule.Name}' has no zone and never applies");
            }

            if (rule.MinWidth <= 0 && rule.MinHeight <= 0 && rule.Libraries.Length == 0)
            {
                problems.Add($"rule '{rule.Name}' has no criterion and blocks nothing");
            }
        }

        return problems;
    }
}
