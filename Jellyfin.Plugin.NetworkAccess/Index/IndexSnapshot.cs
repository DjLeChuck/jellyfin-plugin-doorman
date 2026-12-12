using System;
using System.Collections.Frozen;
using System.Collections.Generic;

namespace Jellyfin.Plugin.NetworkAccess.Index;

public sealed class IndexSnapshot
{
    public IndexSnapshot(IEnumerable<Guid> blockedVersionIds, IEnumerable<Guid> hiddenItemIds, IEnumerable<Guid> sqlExcludedIds, int videoCount)
    {
        BlockedVersionIds = blockedVersionIds.ToFrozenSet();
        HiddenItemIds = hiddenItemIds.ToFrozenSet();
        SqlExcludedIds = [.. sqlExcludedIds];
        VideoCount = videoCount;
        BuiltAtUtc = DateTime.UtcNow;
    }

    public static IndexSnapshot Empty { get; } = new([], [], [], 0);

    public FrozenSet<Guid> BlockedVersionIds { get; }

    public FrozenSet<Guid> HiddenItemIds { get; }

#pragma warning disable CA1819
    // Passed as is to InternalItemsQuery.ExcludeItemIds and to EF Core, which both take arrays.
    public Guid[] SqlExcludedIds { get; }
#pragma warning restore CA1819

    public int VideoCount { get; }

    public DateTime BuiltAtUtc { get; }

    public bool IsBlockedVersion(string? id) => Guid.TryParse(id, out var guid) && BlockedVersionIds.Contains(guid);

    public bool IsHidden(string? id) => Guid.TryParse(id, out var guid) && HiddenItemIds.Contains(guid);
}
