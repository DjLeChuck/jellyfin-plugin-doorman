using System;

namespace Jellyfin.Plugin.Doorman.Configuration;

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

    // Ids of the libraries the rule is limited to; empty means all of them.
    public Guid[] Libraries { get; set; } = [];

    // Tags the rule is limited to, any of them, inherited from the season, the series or a folder; empty means all
    // videos. Libraries and tags both narrow what the rule targets.
    public string[] Tags { get; set; } = [];

    // A version is blocked when any criterion matches: at or above either dimension (0 disables it), or in one of
    // the ranges. With no criterion, what the libraries and tags target is hidden altogether.
    public int MinWidth { get; set; }

    public int MinHeight { get; set; }

    public VideoRangeCategory[] VideoRanges { get; set; } = [];
}
#pragma warning restore CA1819
