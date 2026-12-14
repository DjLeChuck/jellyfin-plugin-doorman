# Jellyfin Network Access

A Jellyfin 12.4 plugin that restricts what clients **outside your local network** can see and play.

> **Status: spike (v0.1.0.0).** One hard-coded rule, no configuration page yet, not published.

## What it does

When a request comes from outside the networks Jellyfin considers local, the plugin hides every
media version at or above 4K:

- an item whose **every** version is 4K is hidden: it disappears from lists, search, latest, next up,
  genres and collections, and its detail page, images and files answer `404`;
- an item with several versions (for example 1080p + 2160p) stays visible, but only exposes the
  allowed versions, in the item details, in `PlaybackInfo` and at streaming time;
- seasons, series and collections whose children are all hidden are hidden too.

A version is "4K" when its width is **>= 3800 px** or its height is **>= 2100 px** (the 4K bucket
of the Jellyfin core, so a 3840x1600 scope movie counts). Versions with unknown dimensions are allowed.

Local clients are never affected.

## How it works

The filtering happens in the library queries, not in the JSON responses, so paging and
`TotalRecordCount` stay correct. The plugin decorates core singletons through the DI container
(the last registration wins):

| Layer | Hook | Covers |
|---|---|---|
| Catalogue | `IItemRepository` decorator adds ids to `ExcludeItemIds` | `/Items`, latest, resume, search, genres, filters |
| Catalogue | `IItemQueryHelpers` decorator adds a `Where` on returned queries | next up, counts, similar items |
| Sources | `IMediaSourceManager` decorator | `MediaSources` in DTOs, `PlaybackInfo`, source choice when streaming |
| Guard | MVC resource filter, answers `404` | hidden item pages and images, blocked `mediaSourceId`, `/Download`, `/File` |
| Index | `RemoteVersionIndex` | blocked versions, hidden items, reduced SQL exclusion list |

The index is rebuilt after every library scan and 30 s after the last item change. A remote request
arriving before the first build waits for it (fail-closed). About 15 s after startup the plugin
checks that every hook is in place and logs either `Network Access: all hooks in place` or an explicit error.

## Requirements

- Jellyfin **12.4** (`targetAbi` 12.4.0.0)
- .NET 10 SDK to build
- The remote user must be allowed remote access. What counts as "local" is set in
  *Dashboard > Networking > LAN Networks*.

## Build

With Nix (provides the .NET 10 SDK, Jellyfin, ffmpeg, jq, curl, sqlite, python):

```sh
nix develop        # or use direnv: the repo ships a .envrc
cd Jellyfin.Plugin.NetworkAccess
dotnet build -c Release
```

Without Nix, install the .NET 10 SDK and run the same `dotnet build`. The build treats warnings as
errors (`AnalysisMode=Recommended`).

## Install

Copy the DLL into the Jellyfin plugin folder, then restart the server:

```sh
dest=/path/to/jellyfin/data/plugins/NetworkAccess_0.1.0.0
mkdir -p "$dest"
cp Jellyfin.Plugin.NetworkAccess/bin/Release/net10.0/Jellyfin.Plugin.NetworkAccess.dll "$dest/"
```

Check the logs for:

```
Network Access: all hooks in place
Network Access index built in ... ms: N videos, X blocked versions, Y hidden items
```

## Configuration

There is no UI yet. `PluginConfiguration` holds the settings (stored in the plugin XML file):

| Setting | Default | Meaning |
|---|---|---|
| `Enabled` | `true` | Turns the restriction on or off |
| `BlockFromWidth` | `3800` | Block versions at least this wide |
| `BlockFromHeight` | `2100` | Block versions at least this tall |
| `HideEmptyParents` | `true` | Hide seasons, series and collections with no visible child |
| `RebuildDebounceSeconds` | `30` | Delay before rebuilding the index after a library change |

## Testing

### Local end-to-end environment

The scripts in `tests/` are plain bash (they need `curl`, `jq`, `ffmpeg` and `sqlite3`) and run a
real Jellyfin from the dev shell, with state under `.dev/` (git-ignored).

1. `tests/local/make-media.sh <dir>`: generates a tiny synthetic library with ffmpeg (4K only,
   1080p + 4K, 1080p only, 3840x1600, series).
2. `dotnet build -c Release` in `Jellyfin.Plugin.NetworkAccess`.
3. `tests/local/start-server.sh`: copies the plugin and starts Jellyfin.
4. `tests/local/provision.sh`: runs the setup wizard, creates the libraries and the test user.
5. `tests/local/set-lan.sh bogus|reset`: sets a bogus LAN subnet (`bogus`) or restores the default
   (`reset`). The script itself always talks to `127.0.0.1`, which stays local. To act as a remote
   client, reach the server through the machine's own non-loopback address (for example
   `JF_URL=http://<lan-ip>:8096`).
6. `tests/e2e.sh`: checks catalogue, direct access and playback. Run it once as local and once as
   remote, with `JF_URL`, `JF_USER`, `JF_PASS`, `UHD_ONLY`, `MIXED`, `MIXED_4K` and `SEARCH` set.
   For SSO accounts, set `JF_TOKEN` (that user's access token, not an API key) instead of the name and
   password. The script fails if a stream serves a file that is not among the sources offered to the client,
   or if a home screen row lists an item the client cannot open.

`tests/local/inflate-db.sh <nb 4K> <nb 1080p>` clones movies in the SQLite database to check
behaviour with tens of thousands of hidden items.

### Harness without a server

`tests/SpikeHarness` exercises the index, the decorators, the MVC filter, the DI wiring (no cycle) and
the ABI checks against `tests/JellyfinStubs`, a copy of the Jellyfin v12.4 signatures:

```sh
dotnet run --project tests/SpikeHarness -- --bench
```

`tests/bench_sqlite.py` measures the SQL cost of large exclusion lists.

## Known limitations

- Requests made with an API key and no user are not filtered in the catalogue; only the MVC guard and
  the media sources apply.
- Playlists are not hidden: a playlist that only contains 4K items shows up empty.
- More than ~32 000 hidden items needs the EF Core JSON collection mode, which the plugin enables on the
  Jellyfin database context. If it could not be applied, the self-diagnostic says so.

## Roadmap

Per-zone policies (LAN, WAN, custom CIDR such as Tailscale) by scope (users, libraries) and restriction
(max resolution, HDR/Dolby Vision, whole libraries, tags); a configuration page with a diagnostic and a
preview of what a remote client sees; real xUnit tests; CI, a `manifest.json` repository and a license.

## Layout

```
Jellyfin.Plugin.NetworkAccess/   the plugin
  Configuration/  Diagnostics/  Filters/  Index/  Infrastructure/  Interception/  Zones/
tests/                            harness, stubs, e2e and local environment scripts
flake.nix                         dev shell
```
