using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Extensions;

namespace Jellyfin.Plugin.Doorman.Index;

// The items carrying a tag named by a rule, their own or an ancestor's, as the core matches the blocked tags of a
// user. BaseItem.GetInheritedTags walks ParentId only and misses a season that has no folder.
internal static class ItemTags
{
    // Tags compare as in the core: case, accents and punctuation do not count.
    public static string[] Clean(IEnumerable<string> tags)
        => tags.Where(t => !string.IsNullOrWhiteSpace(t))
            .Select(t => t.GetCleanValue())
            .Where(t => t.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

    // Values are cleaned. Only the wanted tags are read, so that the size does not follow the library.
    public static Dictionary<Guid, HashSet<string>> Read(IQueryable<ItemValueMap> values, IQueryable<AncestorId> ancestors, string[] wanted)
    {
        var tagged = values.Where(v => v.ItemValue.Type == ItemValueType.Tags && wanted.Contains(v.ItemValue.CleanValue));
        var direct = tagged.Select(v => new { v.ItemId, v.ItemValue.CleanValue }).AsEnumerable()
            .ToLookup(v => v.ItemId, v => v.CleanValue);
        var taggedIds = tagged.Select(v => v.ItemId);
        var below = ancestors.Where(a => taggedIds.Contains(a.ParentItemId))
            .Select(a => new { a.ItemId, a.ParentItemId })
            .AsEnumerable();

        var result = direct.ToDictionary(g => g.Key, g => g.ToHashSet(StringComparer.Ordinal));
        foreach (var link in below)
        {
            if (!result.TryGetValue(link.ItemId, out var tags))
            {
                result[link.ItemId] = tags = new HashSet<string>(StringComparer.Ordinal);
            }

            tags.UnionWith(direct[link.ParentItemId]);
        }

        return result;
    }
}
