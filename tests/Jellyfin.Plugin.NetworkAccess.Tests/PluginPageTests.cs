using System.Linq;
using System.Runtime.CompilerServices;
using Xunit;

namespace Jellyfin.Plugin.NetworkAccess.Tests;

public class PluginPageTests
{
    [Fact]
    public void EveryPageIsEmbedded()
    {
        // Not constructed: the constructor sets the static instance that other tests would then see.
        var plugin = (Plugin)RuntimeHelpers.GetUninitializedObject(typeof(Plugin));

        var resources = typeof(Plugin).Assembly.GetManifestResourceNames();

        Assert.All(plugin.GetPages().Select(p => p.EmbeddedResourcePath), path => Assert.Contains(path, resources));
    }
}
