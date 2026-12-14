using System;
using Jellyfin.Plugin.NetworkAccess.Configuration;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Model.Serialization;

namespace Jellyfin.Plugin.NetworkAccess;

public class Plugin : BasePlugin<PluginConfiguration>
{
    public Plugin(IApplicationPaths applicationPaths, IXmlSerializer xmlSerializer)
        : base(applicationPaths, xmlSerializer)
    {
        Instance = this;
    }

    public static Plugin? Instance { get; private set; }

    public override string Name => "Network Access";

    public override Guid Id => Guid.Parse("3f6c1d2a-8b4e-4c7a-9e51-6d2b7a9c4e10");

    public override string Description => "Hide media versions depending on the client's network zone and user.";

    internal static PluginConfiguration CurrentConfiguration => Instance?.Configuration ?? new PluginConfiguration();
}
