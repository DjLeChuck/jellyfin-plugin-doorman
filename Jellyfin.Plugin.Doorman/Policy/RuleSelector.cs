using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Plugin.Doorman.Configuration;
using Jellyfin.Plugin.Doorman.Index;
using Jellyfin.Plugin.Doorman.Zones;

namespace Jellyfin.Plugin.Doorman.Policy;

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

    // Only the library manager can tell: this problem is not part of Validate.
    public static string UnknownLibrary(RestrictionRule rule, Guid libraryId)
    {
        ArgumentNullException.ThrowIfNull(rule);
        return $"rule '{rule.Name}': unknown library '{libraryId}'";
    }

    // Configuration mistakes that would silently leave something open.
    public static IReadOnlyList<string> Validate(PluginConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var problems = new List<string>();
        var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { NetworkZone.Lan, NetworkZone.Remote };
        known.UnionWith(configuration.Zones.Select(z => z.Name));
        foreach (var issue in ZoneValidator.Validate(configuration.Zones))
        {
            var detail = issue.Value is null ? string.Empty : $" '{issue.Value}'";
            problems.Add($"zone '{configuration.Zones[issue.Zone].Name}': {issue.Kind}{detail}");
        }

        foreach (var rule in configuration.Rules.Where(r => r.Enabled))
        {
            problems.AddRange(rule.Zones.Where(z => !known.Contains(z)).Select(z => $"rule '{rule.Name}': unknown zone '{z}'"));
            if (rule.Zones.Length == 0)
            {
                problems.Add($"rule '{rule.Name}' has no zone and never applies");
            }

            if (!RestrictionIndex.HasVersionCriterion(rule) && rule.Libraries.Length == 0 && rule.Tags.Length == 0)
            {
                problems.Add($"rule '{rule.Name}' has no criterion and blocks nothing");
            }
        }

        return problems;
    }
}
