# Jellyfin Doorman

<img src="images/logo.svg" alt="" width="128">

A Jellyfin 12.4 plugin that restricts what clients can see and play, depending on their network zone
and user.

> **Status: early release (v0.1.3.0).** Rules can use the resolution, the video range (HDR, Dolby Vision), the
> library and tags. The plugin is about videos: other media are not handled.

## What it does

Rules block media versions, or hide whole libraries and tagged titles. By default one rule blocks everything at or above 4K for clients outside the
networks Jellyfin considers local:

- an item whose **every** version is blocked disappears from lists, search, latest, next up, genres and
  collections, and its detail page, images and files answer `404`;
- an item with several versions (for example 1080p + 2160p) stays visible, but only exposes the allowed
  versions, in the item details, in `PlaybackInfo` and at streaming time;
- *Next up* falls back to the primary version when the one you were watching is blocked. *Continue watching*
  keeps it, with its position: a `PlaybackInfo` asking for the blocked source is answered with the allowed
  ones;
- seasons, series and collections whose children are all hidden are hidden too.

The default "4K" is a width **>= 3800 px** or a height **>= 2100 px** (the 4K bucket of the Jellyfin core,
so a 3840x1600 scope movie counts). Versions with unknown dimensions are allowed.

A rule can also block video ranges, for example Dolby Vision away from home. Resolution and ranges add up: a
version is blocked when any of them matches. The choices are:

| `VideoRanges` value | Ranges, as Jellyfin names them |
|---|---|
| `DolbyVision` | `DOVI`: profile 5 (10.0 in AV1), wrong colors on a screen without Dolby Vision |
| `DolbyVisionWithFallback` | every other `DOVI*`: usually playable as HDR10, HLG or SDR |
| `Hdr10` | `HDR10`, `HDR10Plus` |
| `Hlg` | `HLG` |

Each version falls in one choice at most, so `Hdr10` does not block a Dolby Vision version with an HDR10
fallback. To block all Dolby Vision, take the first two. The range is read from the first video stream, as
analyzed by the library scan. SDR versions, and versions with no analyzed stream, match none.

A rule can also be limited to some libraries. With a resolution threshold or ranges, it only blocks the versions
found there. Without any, it hides those libraries altogether: their videos, and the library itself in
*My Media*.

A rule can be limited to some tags in the same way: an item carrying any of them is targeted, with everything
below it (the episodes of a tagged series or season, the videos of a tagged folder) and the extras of a tagged
movie. A tag set on one version counts for all of them. Tags compare as in Jellyfin: case, accents and
punctuation do not count. Without a resolution or a range, what is targeted is hidden, including tagged series,
seasons and collections. Tagging a collection does not reach its movies. With both libraries and tags, a video
must match both, and the library stays in *My Media*.

## Zones and rules

A request belongs to one zone: the first custom zone whose subnets contain its address, otherwise `LAN` or
`Remote` according to the Jellyfin LAN networks. A custom zone therefore replaces them: the default rule
targets `Remote` and does not apply in a custom zone unless the zone is added to it.

A rule names the zones and users it applies to, and what it blocks. Rules only restrict and add up: a
version is blocked as soon as one applicable rule blocks it.

Jellyfin serves streams and images without authentication. When a request carries no user:

- for media (streams, files), **every** rule of the zone applies, so that dropping the token never gives
  more access;
- for images, only the rules without user exceptions apply, so that posters keep working for the users who
  are excepted.

## How it works

The filtering happens in the library queries, not in the JSON responses, so paging and
`TotalRecordCount` stay correct. The plugin decorates core singletons through the DI container
(the last registration wins):

| Layer | Hook | Covers |
|---|---|---|
| Catalogue | `IItemRepository` decorator adds ids to `ExcludeItemIds` | `/Items`, latest, resume, search, genres, filters |
| Catalogue | `IItemQueryHelpers` decorator adds a `Where` on returned queries | next up, counts, similar items |
| Libraries | `IUserViewManager` decorator | *My Media*, and the libraries a search spans |
| Next up | `ITVSeriesManager` decorator | the version of the next episode |
| Sources | `IMediaSourceManager` decorator | `MediaSources` in DTOs, `PlaybackInfo`, source choice when streaming |
| Playback | MVC action filter | drops a blocked `MediaSourceId` from a `PlaybackInfo` request |
| Guard | MVC resource filter, answers `404` | hidden item pages and images, hidden `parentId`, blocked `mediaSourceId`, `/Download`, `/File` |
| Index | `RestrictionIndex` | per set of applicable rules: blocked versions, hidden items, SQL exclusion list |

The index is rebuilt after every library scan and 30 s after the last item change. A request
arriving before the first build waits for it (fail-closed). If the index cannot be built, requests
that need it are refused, except from an administrator signed in from the LAN, and the configuration
page shows the error. About 15 s after startup the plugin
checks that every hook is in place and logs either `Doorman: all hooks in place` or an explicit error.

## Requirements

- Jellyfin **12.4** (`targetAbi` 12.4.0.0)
- .NET 10 SDK to build
- Remote users must be allowed remote access. What counts as "local" is set in
  *Dashboard > Networking > LAN Networks*.

## Build

With Nix (provides the .NET 10 SDK, Jellyfin, ffmpeg, jq, yq, curl, sqlite, python):

```sh
nix develop        # or use direnv: the repo ships a .envrc
dotnet build -c Release
dotnet test
```

Without Nix, install the .NET 10 SDK and run the same commands. The build treats warnings as errors
(recommended analyzers, every security and performance rule, StyleCop). CI also runs `shellcheck` on the scripts,
and CodeQL analyzes the code.

## Install

The server must run Jellyfin **12.4**.

1. In *Dashboard > Plugins*, manage the repositories and add:

   ```
   https://raw.githubusercontent.com/DjLeChuck/jellyfin-plugin-doorman/main/manifest.json
   ```

2. Install *Doorman* from the catalogue.
3. Restart the server.

To install by hand, extract the archive of a [release](https://github.com/DjLeChuck/jellyfin-plugin-doorman/releases)
into a `Doorman_<version>` folder of the Jellyfin plugin folder, then restart. The plugin works, but has no image
in the dashboard: for that, build it and copy the DLL, `meta.json` and `logo.png` from the build output.

Check the logs for:

```
Doorman: all hooks in place
Doorman index built in ... ms: N videos
Doorman profile [rule names]: X blocked versions, Y hidden items, Z ids sent to SQL
```

The second line appears on the first request the rules apply to. Configuration mistakes (unknown zone,
invalid subnet) are logged as errors.

## Configuration

### Behind a reverse proxy

**Declare your proxy, or zones are wrong for the clients behind it.** Zones come from the client address as
Jellyfin sees it. If the proxy is missing from the known proxies (*Dashboard*, *Networking*), Jellyfin places every
client behind it according to the proxy's address: all local, or all remote with a proxy outside the local subnets.
The list accepts subnets; keep them as narrow as you can, since anything in them may name any client address. With
containers, the address Jellyfin sees may be that of a network gateway rather than that of the proxy. Restart
Jellyfin after changing the list.

Doorman warns on its configuration page and in the log when a request still carries `X-Forwarded-For` while coming
from a private address or looking local. It only warns: the zone is unchanged. A proxy that does not send that
header cannot be detected, so check from outside your network that restricted media is hidden.

Open *Dashboard > Plugins > Doorman*. The page edits zones and rules, reports whether every hook is in
place and which zone you are connected from, and previews what a given user cannot see from a zone, according
to the saved rules. Changes apply without a restart. The page is in English or French, following the display
language of the user; diagnostic messages from the server stay in English.

<img src="images/config-page.png" alt="The configuration page: a custom zone and three folded rules" width="600">

[Same page with a rule unfolded](images/config-page-rule.png)

Settings are stored in the plugin XML file
(`plugins/configurations/Jellyfin.Plugin.Doorman.xml`), or set through
`POST /Plugins/3f6c1d2a-8b4e-4c7a-9e51-6d2b7a9c4e10/Configuration`.

| Setting | Default | Meaning |
|---|---|---|
| `Enabled` | `true` | Turns the restrictions on or off |
| `Zones` | none | Custom zones: `Name` and `Subnets` (CIDR blocks or addresses) |
| `Rules` | no 4K when `Remote` | See below |
| `HideEmptyParents` | `true` | Hide seasons, series and collections with no visible child |
| `RebuildDebounceSeconds` | `30` | Quiet time after a library change before the index is rebuilt (1 to 3600). Continuous changes, as during a scan, delay it at most four times as long |

| Rule field | Meaning |
|---|---|
| `Name`, `Enabled` | Name shown in the logs; on or off |
| `Zones` | Zones the rule applies in (`LAN`, `Remote` or custom names) |
| `UserMode`, `Users` | `AllExcept` or `Only` the listed user ids |
| `Libraries` | Library ids the rule is limited to (empty: all). `ItemId` in `GET /Library/VirtualFolders` |
| `MinWidth`, `MinHeight` | Block versions at least this wide or tall (0: not used) |
| `Tags` | Tags the rule is limited to, any of them (empty: all) |
| `VideoRanges` | Block versions in these ranges, see above. With neither size nor range, what `Libraries` and `Tags` target is hidden |

Example, with a Tailscale zone:

```xml
<Zones>
  <NetworkZone>
    <Name>Tailscale</Name>
    <Subnets><string>100.64.0.0/10</string></Subnets>
  </NetworkZone>
</Zones>
<Rules>
  <RestrictionRule>
    <Name>No 4K away from home</Name>
    <Enabled>true</Enabled>
    <Zones><string>Remote</string><string>Tailscale</string></Zones>
    <UserMode>AllExcept</UserMode>
    <Users />
    <MinWidth>3800</MinWidth>
    <MinHeight>2100</MinHeight>
  </RestrictionRule>
  <RestrictionRule>
    <Name>Private stays home</Name>
    <Enabled>true</Enabled>
    <Zones><string>Remote</string><string>Tailscale</string></Zones>
    <UserMode>AllExcept</UserMode>
    <Users />
    <Libraries><guid>9ac817b6-650b-8ddc-de56-a5837d626973</guid></Libraries>
  </RestrictionRule>
  <RestrictionRule>
    <Name>No Dolby Vision away from home</Name>
    <Enabled>true</Enabled>
    <Zones><string>Remote</string></Zones>
    <UserMode>AllExcept</UserMode>
    <Users />
    <VideoRanges>
      <VideoRangeCategory>DolbyVision</VideoRangeCategory>
      <VideoRangeCategory>DolbyVisionWithFallback</VideoRangeCategory>
    </VideoRanges>
  </RestrictionRule>
</Rules>
```

## Testing

### Local end-to-end environment

The scripts in `tests/` are plain bash (they need `curl`, `jq`, [`yq`](https://github.com/mikefarah/yq), `python3`,
`ffmpeg` and `sqlite3`) and run a
real Jellyfin from the dev shell, with state under `.dev/` (git-ignored).

1. `tests/local/make-media.sh .dev/media`: generates a tiny synthetic library with ffmpeg (4K only,
   1080p + 4K, 1080p only, 3840x1600, HDR10, HLG, Dolby Vision, series, tagged titles, and a private library).
2. `dotnet build -c Release`.
3. `tests/local/start-server.sh`: copies the plugin and starts Jellyfin.
4. `tests/local/provision.sh`: runs the setup wizard, creates the libraries, the test user (with a random password
   kept in `.dev/password`, since the server listens on the LAN), a rule
   hiding the private library, one hiding a tag and one blocking Dolby Vision.
5. `tests/local/set-lan.sh bogus|reset`: sets a bogus LAN subnet (`bogus`) or restores the default
   (`reset`). The script itself always talks to `127.0.0.1`, which stays local. To act as a remote
   client, reach the server through the machine's own non-loopback address (for example
   `JF_URL=http://<lan-ip>:8096`).
6. `tests/e2e.sh`: checks catalogue, direct access, playlists and playback. Run it once as local and once as
   remote, with `JF_EXPECT` (`lan` or `remote`, what each row is checked against), `JF_URL`, `JF_USER`, `JF_PASS`, `UHD_ONLY`, `MIXED`, `MIXED_4K` and `SEARCH` set (`provision.sh`
   prints them all, with the optional ones for the other rules).
   For SSO accounts, set `JF_TOKEN` (that user's access token, not an API key) instead of the name and
   password. The script fails if a row is not what `JF_EXPECT` calls for, if a stream serves a file that is
   not among the sources offered to the client, or if a home screen row lists an item the client cannot open.

`tests/local/endpoints.sh`, with the same variables and `JF_URL` on a remote address, takes the inventory of the
server's API: it fails on an operation that is not in `tests/endpoints.txt`, then calls every `GET` as an ordinary user
and anonymously and reports the answers showing something hidden. Run it when the Jellyfin version changes, then
`endpoints.sh --write` once the new operations have been looked at.

`tests/local/inflate-db.sh <nb 4K> <nb 1080p>` clones movies in the SQLite database to check
behaviour with tens of thousands of hidden items.

### Unit tests

`tests/Jellyfin.Plugin.Doorman.Tests` (xUnit, against the real Jellyfin packages) covers the index,
the rules and zones, the decorators, the guard filter and the DI wiring:

```sh
dotnet test
```

`tests/bench_sqlite.py` measures the SQL cost of large exclusion lists.

## Known limitations

- Requests made with an API key and no user are not filtered in the catalogue; only the MVC guard and
  the media sources apply.
- A hidden library can still be named, though not opened: in the unfiltered root listing (`/Items` with
  no parent, not used by the web client) and, for movie and series libraries, in the grouping options of the
  display settings.
- Folders inside a hidden library are not videos: someone who knows the id of one can still open it and read
  its name. Its videos stay hidden.
- Actor and director names are still listed by `/Persons` for users without parental restrictions, and a search can
  return them, as well as the genres of hidden media. The media themselves do not show.
- Playlists themselves are not hidden: hidden items are left out of their content, so a playlist that only holds
  4K items shows up empty. Moving an entry from a restricted zone may put it at the wrong position, since the client
  does not see the hidden ones.
- A movie with an allowed and a blocked version still reports the file path of its main version, which may be the
  blocked one (`Path` in the API). The blocked file can be neither played nor downloaded.
- More than ~32 000 hidden items needs the EF Core JSON collection mode, which the plugin enables on the
  Jellyfin database context. If it could not be applied, the self-diagnostic says so.

## Release

1. Set the new version in `build.yaml`, `meta.json` and the csproj, and date its section in
   [`CHANGELOG.md`](CHANGELOG.md): the release notes and the repository manifest are read from it. Add its
   comparison link at the bottom of the file.
   `scripts/package.sh` checks that the versions agree and that the section exists.
2. Merge into `main`, then push the tag `v<version>`.


The release workflow builds and tests, publishes the archive on GitHub, and adds the version to `manifest.json`
on `main`. Pull `main` afterwards.

## Layout

```
Jellyfin.Plugin.Doorman/   the plugin
  Api/  Configuration/  Diagnostics/  Filters/  Index/  Infrastructure/  Interception/  Policy/  Web/  Zones/
images/                    logo, and the 16:9 banner installed as logo.png
scripts/                   release archive and repository manifest
tests/                     unit tests, e2e and local environment scripts
flake.nix                  dev shell
```

## AI-assisted development

This plugin was developed primarily with an LLM (Claude, through Claude Code), which wrote the code, the tests and
the documentation. The need, the specification and the expected behavior come from the author, who tested each
design step locally and on a real Jellyfin instance, both from the LAN and remotely.

## License

[GPL-3.0](LICENSE).
