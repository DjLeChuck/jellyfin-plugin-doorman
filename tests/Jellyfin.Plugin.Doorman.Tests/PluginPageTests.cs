using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Xunit;

namespace Jellyfin.Plugin.Doorman.Tests;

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

    [Fact]
    public void ManifestMatchesThePlugin()
    {
        var plugin = (Plugin)RuntimeHelpers.GetUninitializedObject(typeof(Plugin));
        var folder = Path.GetDirectoryName(typeof(Plugin).Assembly.Location)!;

        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "meta.json")));
        string Value(string name) => manifest.RootElement.GetProperty(name).GetString()!;

        Assert.Equal(plugin.Id, Guid.Parse(Value("guid")));
        Assert.Equal(plugin.Name, Value("name"));
        Assert.Equal(typeof(Plugin).Assembly.GetName().Version!.ToString(), Value("version"));
        Assert.True(File.Exists(Path.Combine(folder, Value("imagePath"))));
    }
}
