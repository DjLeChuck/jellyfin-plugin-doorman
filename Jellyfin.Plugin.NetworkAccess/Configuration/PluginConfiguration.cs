using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.NetworkAccess.Configuration;

// Arrays, not lists or dictionaries: XmlSerializer appends to an initialized list (the default rule would be
// duplicated at each load) and cannot serialize a dictionary.
#pragma warning disable CA1819
public class PluginConfiguration : BasePluginConfiguration
{
    public bool Enabled { get; set; } = true;

    public bool HideEmptyParents { get; set; } = true;

    public int RebuildDebounceSeconds { get; set; } = 30;

    // Custom zones, tried in order before the built-in LAN and Remote ones.
    public NetworkZone[] Zones { get; set; } = [];

    // Same thresholds as the core's 4K bucket, so a 3840x1600 scope release counts as 4K.
    public RestrictionRule[] Rules { get; set; } =
    [
        new RestrictionRule { Name = "No 4K outside the local network", Zones = [NetworkZone.Remote], MinWidth = 3800, MinHeight = 2100 },
    ];
}
#pragma warning restore CA1819
