using System;
using System.Collections.Generic;
using Jellyfin.Plugin.NetworkAccess.Configuration;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;

namespace Jellyfin.Plugin.NetworkAccess;

public class Plugin : BasePlugin<PluginConfiguration>, IHasWebPages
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

    public IEnumerable<PluginPageInfo> GetPages()
    {
        var folder = $"{GetType().Namespace}.Web";
        return
        [
            new PluginPageInfo { Name = "NetworkAccess", DisplayName = Name, EmbeddedResourcePath = $"{folder}.configPage.html" },
            new PluginPageInfo { Name = "NetworkAccessJs", EmbeddedResourcePath = $"{folder}.configPage.js" },
        ];
    }
}
