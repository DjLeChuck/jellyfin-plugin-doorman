using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Plugin.NetworkAccess.Configuration;

namespace Jellyfin.Plugin.NetworkAccess.Zones;

public enum ZoneIssueKind
{
    EmptyName,
    ReservedName,
    DuplicateName,
    NoSubnet,
    InvalidSubnet,
}

// Zone is the position in the configured list: a name may be the very thing that is wrong.
public sealed record ZoneIssue(int Zone, string Kind, string? Value);

public static class ZoneValidator
{
    public static IReadOnlyList<ZoneIssue> Validate(IReadOnlyList<NetworkZone> zones)
    {
        ArgumentNullException.ThrowIfNull(zones);

        var issues = new List<ZoneIssue>();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < zones.Count; i++)
        {
            var (name, subnets) = (zones[i].Name, zones[i].Subnets);
            void Add(ZoneIssueKind kind, string? value = null) => issues.Add(new ZoneIssue(i, kind.ToString(), value));

            if (string.IsNullOrWhiteSpace(name))
            {
                Add(ZoneIssueKind.EmptyName);
            }
            else if (string.Equals(name, NetworkZone.Lan, StringComparison.OrdinalIgnoreCase)
                     || string.Equals(name, NetworkZone.Remote, StringComparison.OrdinalIgnoreCase))
            {
                Add(ZoneIssueKind.ReservedName, name);
            }
            else if (!names.Add(name))
            {
                Add(ZoneIssueKind.DuplicateName, name);
            }

            if (subnets.Length == 0)
            {
                Add(ZoneIssueKind.NoSubnet);
            }

            foreach (var subnet in subnets.Where(s => !NetworkZoneResolver.TryParseSubnet(s, out _)))
            {
                Add(ZoneIssueKind.InvalidSubnet, subnet);
            }
        }

        return issues;
    }
}
