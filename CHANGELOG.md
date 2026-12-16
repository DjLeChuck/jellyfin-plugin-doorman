# Changelog

All notable changes to this project are documented in this file, following
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/). Versions have four parts, as Jellyfin plugins do.

## [Unreleased]

## [0.1.3.0] - 2026-12-17

### Changed

- On the configuration page, errors and warnings are named in words instead of by their color alone, checkbox
  groups and messages that change are announced by screen readers, and the preview lists the saved zones only.
- The preview API answers 400 to an unknown zone or a missing user, instead of a report with nothing hidden.

### Fixed

- The preview took several seconds on a large library, again at each search. It now shows the index in force, which
  is only rebuilt at once for rules just saved.
- A collection holding only hidden collections could stay visible.
- A library scan was followed by a second, identical index rebuild.
- The status no longer says the plugin is not fully active on a database other than SQLite.
- On the configuration page, a field changed while saving stayed on screen without being saved: the form is now blocked
  meanwhile. A preview made before saving is cleared.
- On the configuration page, a server error while loading or saving left the spinner turning or said nothing, and
  overlapping zone checks could show an outdated result.

## [0.1.2.0] - 2026-12-16

### Fixed

- The content of a playlist listed hidden items, with their details.

### Added

- A warning, on the configuration page and in the log, when a reverse proxy that Jellyfin does not know hides
  where clients are.

## [0.1.1.0] - 2026-12-16

### Fixed

- A blocked version could be downloaded by adding a trailing slash to the `/Download` or `/File` URL.
- Browsing a library, folder or collection without a recursive query listed hidden items.
- Repeating the `parentId` or `mediaSourceId` URL parameter got past the access guard.
- Requests arriving together before the first index build each built the index again.
- Items added during a long scan stayed visible until the library stopped changing.
- A library change could delay the rebuild that applies newly saved rules.
- When the index could not be built, administrators were locked out too: one signed in from the LAN now gets
  through, the failure shows on the configuration page, and the build is not retried on every request.
- A configuration posted with `null` lists no longer breaks the index.
- `PlaybackInfo` answered 404 when a blocked version was named in the URL instead of falling back.
- The self-diagnostic now covers the request filters, and reports a check that could not run.

## [0.1.0.0] - 2026-12-16

First release, for Jellyfin 12.4.

### Added

- Network zones: LAN, Remote and custom subnets.
- Rules per zone and user, on resolution, video range (HDR, Dolby Vision), libraries and tags.
- Fallback to an allowed version when the one being watched is blocked.
- Configuration page in English and French, with a preview of what a user cannot see.

[Unreleased]: https://github.com/DjLeChuck/jellyfin-plugin-doorman/compare/v0.1.3.0...HEAD
[0.1.3.0]: https://github.com/DjLeChuck/jellyfin-plugin-doorman/compare/v0.1.2.0...v0.1.3.0
[0.1.2.0]: https://github.com/DjLeChuck/jellyfin-plugin-doorman/compare/v0.1.1.0...v0.1.2.0
[0.1.1.0]: https://github.com/DjLeChuck/jellyfin-plugin-doorman/compare/v0.1.0.0...v0.1.1.0
[0.1.0.0]: https://github.com/DjLeChuck/jellyfin-plugin-doorman/releases/tag/v0.1.0.0
