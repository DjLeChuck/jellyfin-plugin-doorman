# AGENTS.md

Guidance for AI coding agents working in this repository. See `README.md` for what the plugin does.

## Project

Jellyfin 12.4 plugin (C#, .NET 10) that hides media versions from clients outside the local network.
It is a **spike**: one hard-coded rule (hide versions >= 3800 px wide or >= 2100 px tall for remote clients).
The goal is a robust, shareable plugin with per-zone policies.

## Environment

- The project is shell-agnostic: every script is bash (`#!/usr/bin/env bash`, `set -euo pipefail`), so anyone
  can work on it. Use the flake dev shell (`nix develop`, `.envrc` uses `use flake`). It provides
  `dotnet-sdk_10`, python3, curl, jq, sqlite, jellyfin and jellyfin-ffmpeg.
- Do not use `flake-utils` in `flake.nix`. Edit flakes with `nixfmt` and validate with `nixd` and `nix flake check`.
- Write new scripts in bash, not fish or another shell. Keep them executable and working from any directory.

## Commands

```sh
cd Jellyfin.Plugin.NetworkAccess && dotnet build -c Release     # the build is the static analysis
dotnet run --project tests/SpikeHarness -- --bench              # 49 checks against the Jellyfin stubs, plus bench
```

There is no `make` target. `TreatWarningsAsErrors` and `AnalysisMode=Recommended` are on: a warning fails
the build, so fix it rather than suppressing it (the few `#pragma warning disable` in the code are deliberate
and narrow). The build must pass, and the harness must stay green, after any change.

End-to-end runs use `tests/local/*.sh` and `tests/e2e.sh` against a real Jellyfin (see README). State
lives in `.dev/` (git-ignored). Stop only the processes you started.

## Layout

```
Jellyfin.Plugin.NetworkAccess/
  Plugin.cs, PluginServiceRegistrator.cs   entry point, DI registration, ABI check
  Configuration/   PluginConfiguration (thresholds, Enabled, debounce)
  Zones/           NetworkZoneResolver: is this request remote?
  Index/           RemoteVersionIndex + IndexSnapshot, IndexMaintenanceService, RebuildIndexPostScanTask
  Interception/    decorators of IItemRepository, IItemQueryHelpers, IMediaSourceManager
  Filters/         RemoteAccessGuardFilter (MVC resource filter, answers 404)
  Infrastructure/  InterceptingProxy (DispatchProxy), ServiceCollectionDecoration, DatabaseOptionsConfiguration,
                   ExpressionReferenceFinder
  Diagnostics/     Log (source-generated), DecorationStatus (self-diagnostic)
tests/
  JellyfinStubs/   signatures copied from Jellyfin v12.4 (keep nullability identical)
  SpikeHarness/    console harness, not xUnit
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
- **No HTTP context means not restricted** (`NetworkZoneResolver`). The result is cached in `HttpContext.Items`.
- **`RemoteVersionIndex` resolves `ILibraryManager` lazily through `IServiceProvider`.** Injecting it directly creates
  a cycle: IItemRepository decorator -> index -> ILibraryManager -> IItemRepository. The harness checks this.
- **Fail-closed**: a remote request arriving before the first index build waits for it.
- **The MVC filter is registered with `PostConfigure<MvcOptions>`.** `Configure` would run before `AddJellyfinApi`
  and the filter would be lost.
- **Answer 404, not 403**, so the existence of an item is not confirmed.
- **A version is blocked** when above the threshold; unknown dimensions (0) are allowed. **An item is hidden** when
  all its versions are blocked; seasons, series and BoxSets with no visible child are hidden too.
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

## Conventions

- C# with `Nullable` enabled, `ImplicitUsings` disabled: write the `using` directives.
- Logging goes through the source-generated `Diagnostics/Log`, not ad-hoc `ILogger` calls.
- Code, comments, commit messages and docs are in English.
- Commits follow Conventional Commits (`feat:`, `fix(scope):`, `test:`, `build:`), with a body that explains the why
  when the change is not obvious. Commit only when asked.
- Keep `build.yaml`, the csproj `Version` and `Plugin.cs` (`Id`, `Name`) consistent. The GUID must never change.
- `Jellyfin.*` package versions (12.4.0) and `targetAbi` track the server version: change them together.

## Pitfalls

- Code was first written without access to the real packages; `tests/JellyfinStubs` mirrors v12.4 signatures. When
  the core API changes, update the stubs and the harness along with the plugin.
- Known gaps: API-key requests without a user are not filtered in the catalogue; playlists are not hidden.
