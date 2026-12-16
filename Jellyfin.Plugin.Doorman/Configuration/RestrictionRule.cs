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
    private string[] _zones = [];
    private Guid[] _users = [];
    private Guid[] _libraries = [];
    private string[] _tags = [];
    private VideoRangeCategory[] _videoRanges = [];

    public string Name { get; set; } = string.Empty;

    public bool Enabled { get; set; } = true;

    public string[] Zones
    {
        get => _zones;
        set => _zones = value ?? [];
    }

    public UserMode UserMode { get; set; } = UserMode.AllExcept;

    public Guid[] Users
    {
        get => _users;
        set => _users = value ?? [];
    }

    // Ids of the libraries the rule is limited to; empty means all of them.
    public Guid[] Libraries
    {
        get => _libraries;
        set => _libraries = value ?? [];
    }

    // Tags the rule is limited to, any of them, inherited from the season, the series or a folder; empty means all
    // videos. Libraries and tags both narrow what the rule targets.
    public string[] Tags
    {
        get => _tags;
        set => _tags = value ?? [];
    }

    // A version is blocked when any criterion matches: at or above either dimension (0 disables it), or in one of
    // the ranges. With no criterion, what the libraries and tags target is hidden altogether.
    public int MinWidth { get; set; }

    public int MinHeight { get; set; }

    public VideoRangeCategory[] VideoRanges
    {
        get => _videoRanges;
        set => _videoRanges = value ?? [];
    }
}
#pragma warning restore CA1819
