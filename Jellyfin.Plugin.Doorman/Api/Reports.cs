using System;
using System.Collections.Generic;

namespace Jellyfin.Plugin.Doorman.Api;

public sealed record StatusReport(bool Healthy, IReadOnlyList<string> HookProblems, IReadOnlyList<string> ConfigurationProblems, string? Zone, string? IndexError, string? UndeclaredProxy);

public sealed record PreviewTitle(Guid Id, string Name, int? Year);

// What a client of the given zone and user cannot see. The counts are totals; the title lists hold the first
// matches of the search, out of MatchingMovies and MatchingSeries.
public sealed record PreviewReport(
    IReadOnlyList<string> HiddenLibraries,
    int HiddenMovies,
    int HiddenSeries,
    int HiddenEpisodes,
    int HiddenVideos,
    int VersionsRemovedFromVisible,
    int MatchingMovies,
    int MatchingSeries,
    IReadOnlyList<PreviewTitle> Movies,
    IReadOnlyList<PreviewTitle> Series);
