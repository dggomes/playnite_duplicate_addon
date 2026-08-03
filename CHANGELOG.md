# Changelog

All notable changes to this project are documented here.

Format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/);
versioning follows [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

> Changes to **default copy rules** are always called out explicitly — they silently change what
> newly created library entries look like.

## [Unreleased]

Not yet verified inside Playnite — see the status note in the README.

### Added

- **`Duplicate game...` now loops** — it keeps asking for names until you cancel, so several
  copies from one template take a single trip through the menu. Copies given different names
  are treated as distinct games: it asks whether to badge them and clears the template's
  description and artwork so their own metadata can be downloaded.
- **Automatic metadata download after creation** — drives the metadata extensions you already
  have installed via the SDK's `MetadataPlugin` / `OnDemandMetadataProvider` API. No API key
  and no second metadata client. Only empty fields are filled; tags are merged rather than
  replaced, so the `Remote Play` tag survives.
- **Automatic badging after metadata**, since badging needs a downloaded cover to composite
  onto. Both steps are toggleable in settings.
- **Remote Play cover badges** (#3) — `Apply Remote Play cover badges` composites an Xbox or
  PlayStation badge onto a game's downloaded cover at the validated 810×1080 geometry, saves
  it as artwork owned by that game, and records what it did
  - Badge platform is chosen at creation time in the bulk dialog and carried through
  - Idempotent: re-running is a no-op, and the pristine unbadged cover is preserved so
    `Regenerate` can never stack a second badge
  - Covers that aren't 810×1080 are skipped and reported by default; an opt-in proportional
    fit policy scales the badge instead
  - Per-game failures leave the existing cover untouched and don't abort the batch
  - Uses Playnite's own metadata providers — no second IGDB client or API key
- `Duplicate game...` context-menu command, for one or several selected games
- `Create remote-play copies...` — bulk dialog taking one game name per line, with per-run
  copy rules
- `GameCloneService`: all clone field mapping in one place, with safe-by-default identity
  handling (fresh `Id`, `PluginId` cleared to detach from the source library plugin, play
  history reset)
- Per-clone physical artwork copies via `IGameDatabaseAPI.AddFile`, so removing or re-covering
  one entry can't destroy another's images
- Progress dialog, result summary, and **Undo** for bulk runs
- Auto-selection of created entries in library view, ready for metadata download
- Optional tag / source / platform assignment, reusing existing library objects
- 119 unit tests covering the parser, copy-rule presets, clone field mapping, badge geometry,
  alpha compositing, media ownership, idempotency, non-destructive failure, and metadata
  field resolution across multiple providers
- `build/package.ps1` for Release + `.pext` packaging
- Project documentation: implementation plan, development guide, and verified Playnite SDK notes
- `NOTICE.md` — non-affiliation statement, trademark attributions, and third-party asset
  provenance, including that the bundled Xbox/PlayStation badges are not covered by this
  project's MIT licence
- MIT license, `.gitignore`, contribution guide

[Unreleased]: https://github.com/dggomes/playnite_duplicate_addon/commits/main
