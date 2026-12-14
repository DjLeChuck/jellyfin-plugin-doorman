using System;

namespace Jellyfin.Plugin.NetworkAccess.Configuration;

public enum UserMode
{
    AllExcept,
    Only,
}

// A rule only restricts: a version is blocked as soon as one applicable rule blocks it.
#pragma warning disable CA1819
public class RestrictionRule
{
    public string Name { get; set; } = string.Empty;

    public bool Enabled { get; set; } = true;

    public string[] Zones { get; set; } = [];

    public UserMode UserMode { get; set; } = UserMode.AllExcept;

    public Guid[] Users { get; set; } = [];

    // A version at or above either dimension is blocked. 0 disables the criterion.
    public int MinWidth { get; set; }

    public int MinHeight { get; set; }
}
#pragma warning restore CA1819
