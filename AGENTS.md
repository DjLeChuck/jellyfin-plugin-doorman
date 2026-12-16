# AGENTS.md

Guidance for AI coding agents working in this repository. See `README.md` for what the plugin does.

## Project

Jellyfin 12.4 plugin (C#, .NET 10) that hides media versions depending on the client's network zone and user.
Zones and rules are in place with resolution, video range (HDR, Dolby Vision), libraries and tags as criteria.
Only videos are in scope. The goal is a robust, shareable plugin.

## Environment

- The project is shell-agnostic: every script is bash (`#!/usr/bin/env bash`, `set -euo pipefail`), so anyone
  can work on it. Use the flake dev shell (`nix develop`, `.envrc` uses `use flake`). It provides
  `dotnet-sdk_10`, python3, curl, jq, yq, sqlite, jellyfin and jellyfin-ffmpeg.
- Do not use `flake-utils` in `flake.nix`. Edit flakes with `nixfmt` and validate with `nixd` and `nix flake check`.
- Write new scripts in bash, not fish or another shell. Keep them executable and working from any directory.

## Commands

```sh
dotnet build -c Release     # the build is the static analysis
dotnet test                 # xUnit against the real Jellyfin packages
scripts/package.sh          # dist/doorman_<version>.zip, after checking the versions agree
```

After touching a script or a workflow, run `shellcheck` and `actionlint` (both in the dev shell).

There is no `make` target. `TreatWarningsAsErrors`, `AnalysisMode=Recommended`, every security and performance
rule, and StyleCop (`.editorconfig`) are on for both projects (`Directory.Build.props`): a warning fails the
build, so fix it rather than suppressing it (the few suppressions in the code are deliberate and narrow). The
build and the tests must pass after any change.

End-to-end runs use `tests/local/*.sh` and `tests/e2e.sh` against a real Jellyfin (see README). State
lives in `.dev/` (git-ignored). Stop only the processes you started.

## Layout

```
Jellyfin.Plugin.Doorman/
  Plugin.cs, PluginServiceRegistrator.cs   entry point, DI registration, ABI check
  Configuration/   PluginConfiguration, NetworkZone, RestrictionRule
  Api/             DoormanController: status, zone checks and preview, administrators only
  Web/             configPage.html + configPage.js, embedded resources
  Zones/           NetworkZoneResolver: which zone is this request from?
  Policy/          RuleSelector (which rules apply), AccessPolicy (what this request may not see)
  Index/           RestrictionIndex + IndexSnapshot, IndexMaintenanceService, RebuildIndexPostScanTask
  Interception/    decorators of IItemRepository, IItemQueryHelpers, IMediaSourceManager, IUserViewManager,
                   ITVSeriesManager
  Filters/         AccessGuardFilter (MVC resource filter, answers 404), SourceFallbackFilter and
                   BrowseExclusionFilter and PlaylistFilter (MVC action filters)
  Infrastructure/  InterceptingProxy (DispatchProxy), ServiceCollectionDecoration, DatabaseOptionsConfiguration,
                   ExpressionReferenceFinder
  Diagnostics/     Log (source-generated), DecorationStatus (self-diagnostic)
scripts/           package.sh (release archive), update-manifest.sh (plugin repository), changelog.sh
.github/workflows/ ci.yml, codeql.yml, release.yml (on a v<version> tag); actions pinned by commit SHA
tests/
  Jellyfin.Plugin.Doorman.Tests/     xUnit + NSubstitute
  local/*.sh, e2e.sh, bench_sqlite.py
```

## Architecture rules (do not break)

- **Filter in the SQL, never in the JSON.** Rewriting responses breaks paging and `TotalRecordCount`.
  Decorate core singletons instead; in DI the last registration wins, so plugins decorate by replacing the descriptor.
- **Use `InterceptingProxy<T>` (DispatchProxy)**, not hand-written decorators: members added to an interface by a
  future Jellyfin version are relayed automatically.
- **Decorate with `ServiceCollectionDecoration.TryDecorate`**, which replaces the `ServiceDescriptor` whatever
  its registration kind (type, factory, instance). `IMediaSourceManager` is registered by interface only.
- **Only filter queries that carry a `User`.** Scans, tasks and index construction must never be filtered.
  Beware: the HTTP context flows into `Task.Run` started from a request, so the `User` check is what protects.
- **No HTTP context means not restricted** (`NetworkZoneResolver`). The zone is cached in `HttpContext.Items`.
- **Rules only restrict and add up.** No priority, no "allow" rule; exceptions go through the user list.
- **A request without a user gets every rule of the zone for media**, so that dropping the token never gives more
  (streams are anonymous in Jellyfin). Images only get the rules without user exceptions.
- **One snapshot per profile** (set of applicable rules), returned as the same instance: the helpers decorator
  recognizes an exclusion list by reference. Ask `AccessPolicy`, never the index directly.
- **The configuration page builds HTML from user-controlled names** (users, libraries, rules): escape them. A saved
  id or zone that no longer exists stays listed, so that saving does not silently drop it. Its texts live in the
  `strings` table of `configPage.js`: add every new one in both `en` and `fr`.
- **Every server call of the configuration page handles its failure** and says so in the page, in `en` and `fr`.
  Calls that may overlap show only the latest answer, and nothing is saved that the server has not checked.
  Warnings and errors go through `notice` (never color alone), text rewritten in a live region through `show`.
- **Configuration uses arrays**: `XmlSerializer` appends to an initialized list and cannot write a dictionary.
- **`RestrictionIndex` resolves `ILibraryManager` lazily through `IServiceProvider`.** Injecting it directly creates
  a cycle: IItemRepository decorator -> index -> ILibraryManager -> IItemRepository. The tests check this.
- **Fail-closed**: a request arriving before the first index build waits for it. If the index cannot be built,
  `AccessPolicy` lets only a signed-in administrator on the LAN through, to repair the configuration. The guard
  filter asks for the index only when a request names an item, a source or a parent, so that signing in still works.
- **The MVC filter is registered with `PostConfigure<MvcOptions>`.** `Configure` would run before `AddJellyfinApi`
  and the filter would be lost.
- **A card can carry a blocked version id** (*Continue watching* keeps it, for the position) and clients then ask
  `PlaybackInfo` for that source: `SourceFallbackFilter` drops the choice. It reads the request type by name,
  and the self-diagnostic checks it still exists.
- **Non-recursive listings never reach the repository**: the core reads folder, collection and season children in
  memory, so `BrowseExclusionFilter` adds the hidden ids to `excludeItemIds` of `GetItems`.
- **Playlists are the exception to filtering in SQL**: their content is read item by item, so `PlaylistFilter`
  filters the answer. The action loads everything before paging: the filter asks for all of it and pages itself.
- **Recognize an endpoint by its action, not its path**: routing also accepts a trailing slash. The controller and
  action names are strings, so the self-diagnostic checks they still exist.
- **Answer 404, not 403**, so the existence of an item is not confirmed.
- **A rule with libraries and no criterion hides them whole**: the videos, plus the library and its physical
  folders. "My Media" is built in memory, hence the `IUserViewManager` decorator. An item does not know its
  library: the index queries each library named by a rule through `TopParentIds`.
- **Tags are matched as the core matches blocked tags**: own, ancestors (`AncestorIds`, which holds a season
  without a folder), series and season, read by `ItemTags` for the tags the rules name. Do not use
  `GetInheritedTags`. They are united over a version group, since the core does not copy them to local versions,
  and extras get those of their `OwnerId`. A rule with tags and no criterion also hides the tagged containers,
  whatever `HideEmptyParents`, and never the library itself.
- **A version is blocked** when an applicable rule blocks it; unknown dimensions (0) and ranges (null) are allowed. **An item is
  hidden** when all its versions are blocked; seasons, series and BoxSets with no visible child are hidden too.
- **Video ranges are `VideoRangeCategory` values**, derived from `MediaStreamInfos` in one query by `VideoRanges`
  with the core's own `MediaStream.VideoRangeType`. A new version criterion must count in `HasVersionCriterion`,
  or a rule limited to libraries would hide them whole; the page refuses to save such a rule with no criterion.
- **The index must see alternate versions** (`IncludeAlternateVersions = true`, `GroupByPresentationUniqueKey = false`,
  and `IncludeOwnedItems` for local alternates linked by `OwnerId`). It groups by `PrimaryVersionId ?? Id`.
- **`SqlExcludedIds` is not the full hidden list**: it holds primaries, empty parents, and alternates stored in a
  different folder than their primary (the core only excludes an alternate when both share the same `TopParentId`).
  The MVC filter uses the full list.
- **EF Core 10 sends one SQL parameter per `Contains` value**; SQLite refuses more than 32 766. The plugin
  configures the `JellyfinDbContext` for JSON collections (`DatabaseOptionsConfiguration`) and
  `ItemQueryHelpersInterceptor` switches to `EF.Parameter(ids)` above 256 ids. Do not add a predicate twice
  (`ExpressionReferenceFinder`).
- **Self-diagnostic** (`IndexMaintenanceService.VerifyDecorations`, 15 s after start) must keep covering every hook:
  add a check whenever you add a decorator, and keep `VerifyAbi` in `PluginServiceRegistrator` in sync with the
  intercepted method names.

## Definition of done

Assume an attacker who is either a remote user with a valid account or an anonymous client, and who controls the
URL, the query string, the headers and the body. A change is done when its report answers these, saying what was
not verified:

1. **Other paths.** Which other endpoints, queries or in-memory reads return the same data? Cover them or list them
   as known limitations.
2. **Hostile input.** What happens without a user or token, with an unavailable index, and with an invalid or
   unexpected value (trailing slash, other casing, repeated parameter, value in the body and in the URL)?
3. **Cost.** How many SQL queries does it add per request, and how do they and the memory grow with the number of
   videos or hidden items? No query inside a loop on a request path.
4. **Tests.** Which test fails if the protection is removed? Check that it does. A new restriction also gets its
   rows in `tests/e2e.sh`, with the expected value on the LAN and when remote.

Review the diff for security and cost before committing.

## Conventions

- C# with `Nullable` enabled, `ImplicitUsings` disabled: write the `using` directives.
- Logging goes through the source-generated `Diagnostics/Log`, not ad-hoc `ILogger` calls.
- Code, comments, commit messages and docs are in English.
- Commits follow Conventional Commits (`feat:`, `fix(scope):`, `test:`, `build:`), with a body that explains the why
  when the change is not obvious. Commit only when asked.
- Record user-visible changes in `CHANGELOG.md`, under the version to be released.
- Keep `build.yaml`, `meta.json`, the csproj `Version` and `Plugin.cs` (`Id`, `Name`) consistent. The GUID must never change.
- `Jellyfin.*` package versions (12.4.0) and `targetAbi` track the server version: change them together, then run
  `tests/local/endpoints.sh` and look at every new operation before adding it to `tests/endpoints.txt`.

## Pitfalls

- Jellyfin serves some endpoints anonymously: check `[Authorize]` in `Jellyfin.Api` before relying on a user.
- Known gaps: API-key requests without a user are not filtered in the catalogue; playlists themselves are not hidden.
