using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.NetworkAccess.Configuration;

public class PluginConfiguration : BasePluginConfiguration
{
    public bool Enabled { get; set; } = true;

    // Same thresholds as the core's 4K bucket, so a 3840x1600 scope release counts as 4K.
    public int BlockFromWidth { get; set; } = 3800;

    public int BlockFromHeight { get; set; } = 2100;

    public bool HideEmptyParents { get; set; } = true;

    public int RebuildDebounceSeconds { get; set; } = 30;
}
