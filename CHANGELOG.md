# Changelog

All notable changes to this project are documented in this file, following
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/). Versions have four parts, as Jellyfin plugins do.

## [Unreleased]

### Fixed

- A blocked version could be downloaded by adding a trailing slash to the `/Download` or `/File` URL.
- Browsing a library, folder or collection without a recursive query listed hidden items.
- Repeating the `parentId` or `mediaSourceId` URL parameter got past the access guard.
- Requests arriving together before the first index build each built the index again.
- Items added during a long scan stayed visible until the library stopped changing.
- A library change could delay the rebuild that applies newly saved rules.

## [0.1.0.0] - 2026-12-16

First release, for Jellyfin 12.4.

### Added

- Network zones: LAN, Remote and custom subnets.
- Rules per zone and user, on resolution, video range (HDR, Dolby Vision), libraries and tags.
- Fallback to an allowed version when the one being watched is blocked.
- Configuration page in English and French, with a preview of what a user cannot see.
