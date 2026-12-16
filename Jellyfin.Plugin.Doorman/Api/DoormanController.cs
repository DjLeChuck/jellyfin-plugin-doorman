using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Data.Enums;
using Jellyfin.Plugin.Doorman.Configuration;
using Jellyfin.Plugin.Doorman.Diagnostics;
using Jellyfin.Plugin.Doorman.Index;
using Jellyfin.Plugin.Doorman.Policy;
using Jellyfin.Plugin.Doorman.Zones;
using MediaBrowser.Common.Api;
using MediaBrowser.Controller.Dto;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.Doorman.Api;

// What the configuration page needs beyond the standard Jellyfin API.
[ApiController]
[Authorize(Policy = Policies.RequiresElevation)]
[Route("Doorman")]
public class DoormanController : ControllerBase
{
    // A glance at what is hidden; anything else is one search away.
    private const int TitleLimit = 50;

    private readonly RestrictionIndex _index;
    private readonly NetworkZoneResolver _zone;
    private readonly ILibraryManager _libraryManager;

    public DoormanController(RestrictionIndex index, NetworkZoneResolver zone, ILibraryManager libraryManager)
    {
        _index = index;
        _zone = zone;
        _libraryManager = libraryManager;
    }

    [HttpGet("Status")]
    public ActionResult<StatusReport> GetStatus()
    {
        var configuration = Plugin.CurrentConfiguration;
        var unknownLibraries = configuration.Rules
            .Where(r => r.Enabled)
            .SelectMany(r => r.Libraries
                .Where(id => _libraryManager.GetItemById(id) is not CollectionFolder)
                .Select(id => $"rule '{r.Name}': unknown library '{id}'"));

        // Resolved first: this very request may be the one that reveals a proxy.
        var zone = _zone.ResolveZone();

        return new StatusReport(
            DecorationStatus.IsHealthy,
            DecorationStatus.Problems.Select(p => $"{p.Key}: {p.Value}").ToArray(),
            [.. RuleSelector.Validate(configuration), .. unknownLibraries],
            zone,
            _index.LastError,
            _zone.UndeclaredProxy);
    }

    // The tags carried by anything video, for the rule editor. The query has no user: nothing is filtered.
    [HttpGet("Tags")]
    public ActionResult<IReadOnlyList<string>> GetTags()
        => Ok(_libraryManager.GetTagNames(new InternalItemsQuery
        {
            IncludeItemTypes =
            [
                BaseItemKind.Movie, BaseItemKind.Series, BaseItemKind.Season, BaseItemKind.Episode, BaseItemKind.Video,
                BaseItemKind.MusicVideo, BaseItemKind.BoxSet, BaseItemKind.Folder,
            ],
            Recursive = true,
        }));

    // Checked here so that the page accepts exactly what the resolver will read.
    [HttpPost("ValidateZones")]
    public ActionResult<IReadOnlyList<ZoneIssue>> ValidateZones([FromBody] NetworkZone[] zones)
        => zones.Contains(null!) ? BadRequest() : Ok(ZoneValidator.Validate(zones));

    [HttpGet("Preview")]
    public ActionResult<PreviewReport> GetPreview([FromQuery] string zone, [FromQuery] Guid userId, [FromQuery] string? search = null)
    {
        // An answer for a zone or a user that no request can have would read as "nothing is hidden".
        if (userId == Guid.Empty || !IsZone(zone))
        {
            return BadRequest();
        }

        // The rules just saved must show: do not wait for the background rebuild.
        _index.EnsureCurrent();

        var snapshot = _index.SnapshotFor(zone, userId, UnknownUser.AllRules);

        var hidden = Items(snapshot.HiddenItemIds);
        var movies = hidden.Where(i => i is Movie { PrimaryVersionId: null }).ToList();
        var series = hidden.OfType<Series>().ToList();
        var episodes = hidden.Count(i => i is Episode { PrimaryVersionId: null });
        var videos = hidden.Count(i => i is Video { PrimaryVersionId: null } and not Movie and not Episode);

        var matchingMovies = Matching(movies, search);
        var matchingSeries = Matching(series, search);

        return new PreviewReport(
            hidden.OfType<CollectionFolder>().Select(l => l.Name).Order().ToArray(),
            movies.Count,
            series.Count,
            episodes,
            videos,
            snapshot.BlockedVersionIds.Count(id => !snapshot.HiddenItemIds.Contains(id)),
            matchingMovies.Length,
            matchingSeries.Length,
            Titles(matchingMovies),
            Titles(matchingSeries));
    }

    private static bool IsZone(string? zone)
        => Plugin.CurrentConfiguration.Zones.Select(z => z.Name)
            .Append(NetworkZone.Lan)
            .Append(NetworkZone.Remote)
            .Contains(zone, StringComparer.OrdinalIgnoreCase);

    // In one query. It carries no user: nothing is filtered.
    private IReadOnlyList<BaseItem> Items(FrozenSet<Guid> ids)
        // An empty list of ids would not restrict the query at all.
        => ids.Count == 0
            ? []
            : _libraryManager.GetItemList(new InternalItemsQuery
            {
                ItemIds = [.. ids],

                // Extras and local versions too, as they are counted.
                IncludeOwnedItems = true,
                IncludeAlternateVersions = true,
                GroupByPresentationUniqueKey = false,
                DtoOptions = new DtoOptions(false),
            });

    private static BaseItem[] Matching(IEnumerable<BaseItem> items, string? search)
        => string.IsNullOrWhiteSpace(search)
            ? items.ToArray()
            : items.Where(i => i.Name.Contains(search.Trim(), StringComparison.CurrentCultureIgnoreCase)).ToArray();

    private static PreviewTitle[] Titles(IEnumerable<BaseItem> items)
        => items.OrderBy(i => i.SortName, StringComparer.OrdinalIgnoreCase)
            .Take(TitleLimit)
            .Select(i => new PreviewTitle(i.Id, i.Name, i.ProductionYear))
            .ToArray();
}
