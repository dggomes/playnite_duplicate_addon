# Changelog

All notable changes to this project are documented here.

Format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/);
versioning follows [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

> Changes to **default copy rules** are always called out explicitly — they silently change what
> newly created library entries look like.
>
> The 0.x entries below are development history. Those pre-release builds have been removed, so
> only 1.0.0 and later have download pages.

## [1.0.0] — 2026-08-03

First stable release. Verified end to end in a real Playnite library: entries created,
metadata downloaded from IGDB, covers badged, platforms switched.

`Paste list...` accepts **commas as well as lines**. A single line of names splits on commas;
a multi-line paste splits on lines and leaves commas alone, so a title like *Papers, Please*
survives intact.

**`Set all badges...`** replaces the old "set all to first" button. It asks which badge you
want and applies it to every row, rather than making you set row one and copy it down.

`Download metadata and badge covers` **always asks which badge to apply**, offering to keep
whatever is already recorded. It used to reuse the recorded platform silently when every
selected entry agreed — which is exactly the case where someone is running it by hand to
change their mind.

It also gains **`Re-download everything`**, which replaces existing metadata rather than only
filling gaps, so a stale cover or description can be refreshed. Providers still only overwrite
a field when they actually return a value for it, so a failed lookup can't blank anything.

**Badging now adds the `Remote Play` tag** if it isn't there, from every path — the finish
chain, `Apply cover badges`, and `Switch badge platform`. Existing tags are kept and the entry
is only written when something is genuinely missing. Previously tags were applied at creation
only, so an entry badged later never got one.

Targets **SDK 6.13** rather than 6.16 — the lowest that carries every API the add-on calls.
Playnite hides a package whose required API version exceeds the host's SDK, silently and with
no error, so building against the newest SDK locked out everyone on an older Playnite for no
benefit. Verified by compiling against each version in turn; 6.12 and below fail on
`OpenEditDialog`, which `Pick each match` needs.

The result dialog is themed. `ShowMessage` with a custom button list renders unthemed —
white background, white text — regardless of how many buttons it carries, so the run summary
came up blank after a duplicate. It now uses a window this add-on builds itself, which is what
every other prompt already did. **No dialog in the add-on uses that overload any more.**

The `Remote Play` tag is **driven by the badge again**, not added to everything. A row you give
a badge gets tagged; a row without one doesn't, so a plain duplicate never picks up a
cloud-gaming tag it has no business having. The dialog's tag box is now for tags you want on
every row regardless, and starts empty.

The tag box accepts **several tags**, separated by commas or semicolons — so entries can be
tagged `Remote Play, Cloud` in one go. Whitespace is trimmed and duplicates dropped. The same
applies to the prefill in settings.

The entry rows in the create dialog size to their content. They previously claimed a fixed
share of the window whatever the list length, which left a large gap under a short list while
squeezing the options below it — the copy-rule section was scrolling and clipped. The options
now take that space instead, and the rows scroll only once the list outgrows them.

Everything below is the accumulated 0.x history, kept because the copy-rule defaults and the
badge behaviour changed several times along the way.

## 0.10.0 — 2026-08-03

### Changed

- **`Duplicate entry...` now starts with launch settings only** — the launch action and install
  directory/state — rather than everything ticked. Scripts, links, organization and all the
  title-specific fields are off, since the metadata download fills those in per entry. Tick
  anything back on that you do want.

  This also removes the rule-adjusting that used to happen *after* the dialog closed. The
  dialog now shows exactly what will be copied, and that's what gets copied.

- **`After creating` moved to the top of the options**, above artwork, tag and the copy rules.
  It's the choice that most changes the outcome, and the copy rules are correct by default.

- **The `Remote Play` tag is now prefilled** into the create dialog, so every entry gets it
  unless you clear the box. It used to be added silently, and only to badged entries.

  Being prefilled rather than forced means it's visible before anything is created, and
  clearing the box genuinely means no tag — nothing reinstates it afterwards. The name is still
  configurable in settings.

### Removed

- **`Correct each title`.** `Pick each match` covers the same ground and does it better: you
  see the actual search results instead of guessing at a title and hoping.

## 0.9.0 — 2026-08-03

### Changed

- **`Create multiple copies...` is gone.** Since 0.8.1 it opened the same dialog as
  `Duplicate entry...`, so it was two menu entries for one thing. `Duplicate entry...` now
  covers both: the first row is prefilled `Name (Copy)`, and you add rows for as many as you
  want.

  Nothing is lost. Keep the prefilled name and you get a straight copy that inherits
  everything, as before. Rename the rows and they're treated as distinct games — launch
  settings only, everything title-specific left for the metadata download, exactly what
  `Create multiple copies...` used to default to.

- **Removed a redundant badge prompt.** Duplicating renamed entries asked which badge to apply
  *after* the dialog had already asked per row, and then discarded the answer. The per-row
  choice is the one that counts.

### Fixed

- **Badging an entry whose cover had been replaced restored the old artwork.** Download a
  better cover for an already-badged entry, badge it again, and the previous image came back.

  The unbadged original is preserved so that regenerating and switching platforms can composite
  from clean artwork instead of stacking badges. But it was trusted whenever it existed —
  including after the cover had been replaced, at which point it describes an image the user has
  deliberately thrown away.

  It's now only used while the entry still wears the badge made from it. Once the cover changes,
  the new one is badged and becomes the pristine original for future switches.

## 0.8.2 — 2026-08-03

### Fixed

- **Badging an entry whose cover had been replaced restored the old artwork.** Download a
  better cover for an already-badged entry, badge it again, and the previous image came back.

  The unbadged original is preserved so that regenerating and switching platforms can composite
  from clean artwork instead of stacking badges. But it was trusted whenever it existed — including
  after the cover had been replaced, at which point it describes an image the user has
  deliberately thrown away.

  It's now only used while the entry still wears the badge made from it. Once the cover changes,
  the new one is badged and becomes the pristine original for future switches.

## 0.8.1 — 2026-08-03

### Fixed

- **The name prompt in `Duplicate entry...` rendered as a blank white box.** It used Playnite's
  own `SelectString` window, which comes up unthemed on some setups — white background, white
  text. Two attempts to fix it around the edges didn't land, so the dependency is gone instead.

  `Duplicate entry...` now opens **the same row-based dialog as `Create multiple copies...`**,
  with the first row prefilled `Name (Copy)`. That dialog was already confirmed to render
  correctly, and it brings the badge selector and finishing choice along with it — so both
  creation paths are now literally the same window.

  The remaining prompts that used `SelectString` — pasting a list, correcting a title — now use
  a themed input window built the same way. **The add-on no longer calls `SelectString` at all.**

## 0.8.0 — 2026-08-03

### Added

- **GeForce NOW and Amazon Luna badges.** Four services now ship badges — Xbox, PlayStation,
  GeForce NOW, Amazon Luna — and each entry picks its own, so one batch can mix them freely.
  Both new images are 261×282 with transparency, matching the existing pair exactly.
- Each service has its own badge-path override in settings, as Xbox and PlayStation already did.

### Changed

- Every platform list — the per-row dropdown, the badge chooser, the switch dialog, the
  settings overrides — is now generated from a single list rather than hardcoded in five
  places. Adding a service means editing one file, and the tests assert that every listed
  service has both a display name and a badge file.

## 0.7.1 — 2026-08-03

### Fixed

- **The choice dialogs laid out wrong.** They set `SizeToContent` and `ResizeMode` on a window
  from `Dialogs.CreateWindow`, which carries Playnite's custom chrome as a control template —
  so WPF measured the template instead of the content. They now use an explicit size and a
  scrolling container, matching the create dialog that renders correctly.
- Prompts that Playnite sizes its own window to are now one short line, with the context moved
  into the caption, so the window can't be stretched by its own message.

## 0.7.0 — 2026-08-03

### Changed

- **`Pick each match` is now the first and default option** everywhere it's offered. It's the
  only mode that can't land on the wrong game.

### Added

- **Matching mode is now offered at creation time**, not just afterwards. `Create multiple
  copies...` has an *After creating* selector, and `Duplicate entry...` asks once the names are
  in — so you can pick matches by hand without creating first and running a second command.
  All three paths share one pipeline, so they behave identically.
- **`Switch badge platform...`** — change entries between Xbox and PlayStation, or remove the
  badge entirely and restore the original cover.

  Switching always composites from the preserved unbadged original rather than the current
  cover, so Xbox → PlayStation *replaces* the badge instead of stacking a second one on top.
  Entries badged before that original was preserved can't be switched, and say so.

## 0.6.1 — 2026-08-03

### Fixed

- **`Pick each match` was invisible**, which is why the option never appeared.
  `ShowMessage` with a custom option list appends every button to a single row and sizes the
  window to the *message text* — four options pushed the last two outside the window entirely.
  The same dialog also rendered with an unthemed white background and white-on-white text.

  Both prompts now use a purpose-built themed window: one full-width button per option, each
  carrying its own explanation instead of everything being crammed into the message.

- **Unreadable dark text on dark backgrounds.** A `TextBlock` created in code doesn't inherit
  Playnite's theme colour — it falls back to the WPF default, which is near-black. Every text
  element the add-on builds is now bound to the theme's own `TextBrush`, so it follows whatever
  theme is active.

## 0.6.0 — 2026-08-03

### Fixed

- **Playnite could crash on the next click after a metadata or badge run**, with an
  `ArgumentOutOfRangeException` deep in WPF's `ListCollectionView` — no frames from this add-on
  and often tens of seconds later, which made it look unrelated.

  Cause: `Database.Games.Get(id)` returns the live instance Playnite's UI is data-bound to, and
  this add-on was writing to it directly from the background thread that
  `ActivateGlobalProgress` runs on. That raises `PropertyChanged` across threads into a bound
  collection view, whose index then goes stale.

  Everything is now applied to a copy, which is what gets persisted — the same approach
  Playnite's own metadata downloader takes, for the same reason.

### Added

- **`Pick each match`** when finishing entries — opens Playnite's own game editor for each
  entry, where `Download Metadata` gives you a real search with a list of results to choose
  from. Covers are badged afterwards.

  This is the only way an add-on can offer a result picker. Metadata plugins expose no
  candidate search: `MetadataPlugin` hands back the single match it settled on and nothing
  else, so there is no list for a plugin to display. The one real picker lives inside
  Playnite's editor, reached via `IMainViewAPI.OpenEditDialog`.

`Download metadata and badge covers` now offers three modes: **Use entry names**,
**Correct each title**, and **Pick each match**.

## 0.5.2 — 2026-08-03

### Added

- **`Pick each match`** when finishing entries — opens Playnite's own game editor for each
  entry, where `Download Metadata` gives you a real search with a list of results to choose
  from. Covers are badged afterwards.

  This is the only way an add-on can offer a result picker. Metadata plugins expose no
  candidate search: `MetadataPlugin` hands back the single match it settled on and nothing
  else, so there is no list for a plugin to display. The one real picker lives inside
  Playnite's editor, and `IMainViewAPI.OpenEditDialog` is the supported way to reach it —
  unlike driving a provider's own picker, which froze the app in 0.5.0.

`Download metadata and badge covers` now offers three modes: **Use entry names**,
**Correct each title**, and **Pick each match**.

## 0.5.1 — 2026-08-03

### Fixed

- **`Choose each match` froze Playnite to a black screen and crashed it.** Removed.

  It relied on the metadata provider showing its own modal match picker
  (`MetadataRequestOptions` with `backgroundDownload: false`). That turns out to be off the
  supported path: Playnite's own bulk downloader passes `true` on every call and never uses
  interactive mode, which exists for one specific place in Playnite's own UI.

  Replaced with **`Correct each title`**, which solves the same problem safely. You give the
  exact official title to search for, up front, on the UI thread with nothing slow happening;
  matching then runs in the background as normal. The entry keeps its own name either way.

  Cancelling one title skips that entry rather than the run. When something still can't be
  matched, the result now points at Playnite's own edit dialog, which has a proper interactive
  metadata search.

## 0.5.0 — 2026-08-03

### Changed

- **Badge fit policy now defaults to proportional.** Strict was the original choice, made
  before there was any real data. In practice metadata providers return covers in a spread of
  sizes — 600×800 and 810×1080 in the same batch — and strict silently skipped about half of
  them. Scaling by cover width preserves the badge's aspect ratio and bottom-right anchoring,
  so refusing to badge was the worse trade. Strict is still available in settings.
- Skip messages now name the offending entry and its actual cover size, rather than just a
  count.

### Added

- **Automatic `Remote Play` tag** on entries that carry a badge. Applied only to entries with
  a platform selected, so a general-purpose duplicate run never picks up a cloud-gaming tag it
  has no business having. The tag name is configurable, blank disables it, and an optional
  second tag names the service (`Xbox Remote Play`, `PlayStation Remote Play`) for filtering
  one apart from the other.
- **`Choose each match` when finishing entries manually.** `Download metadata and badge covers`
  now offers a choice: match automatically as before, or step through entries one at a time —
  correcting the search title and picking the right result from the provider's own picker.
  Fixes ambiguous titles matching the wrong game (typing "Avatar" and getting the wrong one).
  - The search title is independent of the entry name, so the entry keeps what you called it
  - Interactive matching runs on the UI thread rather than inside a progress dialog, because
    the provider's picker is modal
  - Cancelling one entry's prompt skips that entry, not the whole run

## 0.4.0 — 2026-08-03

### Changed

- **Copy-rule change: creating multiple copies now inherits only the launch settings.**
  `Copy launch actions` and `Copy install directory and install state` stay on; scripts, links,
  and source/platform/category/tag grouping are now **off** by default. Those describe the
  template's own title rather than the games being created from it, and a metadata download
  fills the rest in per entry. Anything you do want is one tick away in the create dialog.
  Exact copies (`Duplicate entry...` with the template's own name) are unaffected.

- **The create dialog is now a row list, not a free-text box.** One row per entry, each with
  its own name and its own **badge selector** — Xbox, PlayStation, or none. A batch can mix
  platforms, and the choice is recorded per entry at creation, so badging picks it up later
  without asking again.
  - Typing in the last row appends a new one, so long lists need no clicking
  - `Paste list...` still fills rows from a pasted block, one name per line
  - `Set all badges to first` copies row one's selection down the list
  - New rows inherit the previous row's badge, since a batch is usually one platform
  - Blank rows and duplicate names within the run are dropped silently

## 0.3.0 — 2026-08-03

### ⚠️ Breaking: the extension Id changed

**Uninstall 0.2.0 or earlier before installing 0.3.0**, or Playnite will show both side by side
with duplicate menu entries.

The Id had kept the add-on's original `RemotePlayDuplicator_…` name so earlier installs would
update in place. That left the old name visible in the install folder and the package filename.
It's now `LibraryEntryDuplicator_c8f78bcb-…`, with a matching plugin Guid.

Playnite keys the plugin's user-data directory on that Guid, so badge history and preserved
original covers do not carry across. Badged covers themselves are unaffected — they live in the
game's own media, not the add-on's. After upgrading, `Regenerate cover badges` can't reach
pre-0.3.0 originals; `Apply cover badges` on an unbadged cover works normally.

### Added

- **`Download metadata and badge covers`** — runs the full finishing chain over any selection,
  not just freshly created entries. The two steps are order-dependent (badging needs a cover),
  so if metadata didn't produce one at creation time — no provider match, a provider outage, or
  the automatic steps switched off — this picks both up afterwards without recreating anything.

### Changed

- Menu commands now say "entry" rather than "game", matching the rename
- Metadata provider discovery is logged: which providers were found, or a warning naming the
  likely cause when none were. Per-entry metadata results are logged with the field count and
  source, so a run that finds nothing can be diagnosed from `playnite.log`.

## 0.2.0 — 2026-08-03

### Renamed: Remote Play Duplicator → **Library Entry Duplicator**

The add-on was built to solve a cloud-gaming problem, but that turned out to be one instance of
a much more general one: *one launch configuration, many library entries*. Emulator profiles,
modded variants, alternate launch configs and multi-account entries all have the same shape. The
name now reflects the tool rather than the use case that prompted it, and the README documents
the cloud-gaming origin as the author's primary use.

- Menu section is now `Duplicate Entry`; commands are `Duplicate entry...`,
  `Create multiple copies...`, `Apply cover badges`
- Assembly, namespace and project renamed to `LibraryEntryDuplicator`
- **The extension `Id` and plugin `Guid` are deliberately unchanged.** They key the install
  folder, update identity, and user-data directory — renaming them would make Playnite treat
  this as a different extension and orphan existing installs. Updating in place works normally.
- **Copy-rule change:** the bulk preset no longer adds a `Remote Play` tag, and no longer
  presets a source or platform. A general-purpose duplicator shouldn't assume the use case.
  Tagging, source and platform overrides are all still available — now opt-in.
- Copy-rule presets renamed: `SingleDuplicateDefaults` → `ExactCopyDefaults`,
  `BulkRemoteDefaults` → `DistinctEntryDefaults`. Saved settings reset to defaults once.
- Cover badging is unchanged but framed as what it is: an **optional** extra for remote-play
  entries, off unless you pick a platform.

### Added

- **`Duplicate entry...` now loops** — it keeps asking for names until you cancel, so several
  copies from one template take a single trip through the menu. Copies given different names
  are treated as distinct games: it asks whether to badge them and clears the template's
  description and artwork so their own metadata can be downloaded.
- **Automatic metadata download after creation** — drives the metadata extensions you already
  have installed via the SDK's `MetadataPlugin` / `OnDemandMetadataProvider` API. No API key
  and no second metadata client. Only empty fields are filled; tags are merged rather than
  replaced, so any tag you added survives.
- **Automatic badging after metadata**, since badging needs a downloaded cover to composite
  onto. Both steps are toggleable in settings.
- **Optional cover badges** — `Apply cover badges` composites an Xbox or
  PlayStation badge onto a game's downloaded cover at the validated 810×1080 geometry, saves
  it as artwork owned by that game, and records what it did
  - Badge platform is chosen at creation time in the bulk dialog and carried through
  - Idempotent: re-running is a no-op, and the pristine unbadged cover is preserved so
    `Regenerate` can never stack a second badge
  - Covers that aren't 810×1080 are skipped and reported by default; an opt-in proportional
    fit policy scales the badge instead
  - Per-game failures leave the existing cover untouched and don't abort the batch
  - Uses Playnite's own metadata providers — no second IGDB client or API key
- `Duplicate entry...` context-menu command, for one or several selected games
- `Create multiple copies...` — bulk dialog taking one game name per line, with per-run
  copy rules
- `GameCloneService`: all clone field mapping in one place, with safe-by-default identity
  handling (fresh `Id`, `PluginId` cleared to detach from the source library plugin, play
  history reset)
- Per-clone physical artwork copies via `IGameDatabaseAPI.AddFile`, so removing or re-covering
  one entry can't destroy another's images
- Progress dialog, result summary, and **Undo** for bulk runs
- Auto-selection of created entries in library view, ready for metadata download
- Optional tag / source / platform assignment, reusing existing library objects
- 122 unit tests covering the parser, copy-rule presets, clone field mapping, badge geometry,
  alpha compositing, media ownership, idempotency, non-destructive failure, and metadata
  field resolution across multiple providers
- `build/package.ps1` for Release + `.pext` packaging
- Project documentation: implementation plan, development guide, and verified Playnite SDK notes
- `NOTICE.md` — non-affiliation statement, trademark attributions, and third-party asset
  provenance, including that the bundled Xbox/PlayStation badges are not covered by this
  project's MIT licence
- MIT license, `.gitignore`, contribution guide

## [0.1.0-preview] — 2026-08-03

First installable build. Superseded by 0.2.0.

[1.0.0]: https://github.com/dggomes/playnite-library-entry-duplicator/releases/tag/v1.0.0
