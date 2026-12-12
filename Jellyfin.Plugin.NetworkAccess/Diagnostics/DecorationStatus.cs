using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;

namespace Jellyfin.Plugin.NetworkAccess.Diagnostics;

public static class DecorationStatus
{
    private static readonly ConcurrentDictionary<string, string> _problems = new();

    public static IReadOnlyDictionary<string, string> Problems => _problems;

    public static bool IsHealthy => _problems.IsEmpty;

    public static void Report(string component, string problem) => _problems[component] = problem;

    public static string Summary()
        => IsHealthy ? "all hooks in place" : string.Join("; ", _problems.Select(p => $"{p.Key}: {p.Value}"));
}
