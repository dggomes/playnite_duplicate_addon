# Library Entry Duplicator — Implementation Plan

SDK facts verified 2026-08-03 against Playnite source, API docs, and NuGet.
Supporting detail in [`sdk-notes.md`](sdk-notes.md); build environment in
[`development.md`](development.md).

> Platform and product names throughout this document (Xbox, PlayStation, GeForce NOW, Steam,
> Better xCloud, Moonlight, …) describe what the add-on interoperates with. This is an
> independent, unofficial project with no affiliation to any of them — see
> [`NOTICE.md`](../NOTICE.md).

## 0. Development environment

Playnite, Toolbox.exe, and .NET Framework WPF XAML compilation are all **Windows-only**. Every
acceptance criterion below is verified on Windows, in a real Playnite profile. Code may be
authored anywhere; it cannot be built or run without Windows.

Requirements: Visual Studio 2022 or Rider, the .NET Framework 4.6.2 targeting pack, Playnite
installed, and `Toolbox.exe` from the Playnite install directory. Playnite's docs explicitly
warn off VS Code, whose C# tooling only supports .NET 5+.

Dev loop: build → register the output folder under `Settings > For developers > External
extensions` → restart Playnite. Extensions load at startup, so every change needs a restart.

Full setup, cross-machine authoring options, and packaging: [`development.md`](development.md).

## 1. Objective

Solve the general shape: **one launch configuration, many library entries.**

Two workflows:

1. Duplicate a selected Playnite entry into a new manual entry — one at a time, repeatedly.
2. Bulk-create many entries from one template, where every created entry keeps the same launch
   action but gets its own name and metadata.

### Where it came from

The motivating case, and the author's own primary use, is cloud gaming. One Better xCloud /
Xbox Cloud Gaming template entry launches Microsoft Edge's PWA wrapper (`msedge_proxy.exe` with
an Xbox web app ID); the goal is separate entries — *Halo Infinite*, *Forza Horizon 5*,
*Gears 5* — each looking like its own game, supporting metadata download, and launching the
same remote-play target. Optionally with a badge on the cover marking it as streamed.

That turned out to be **one instance of a much more general problem**, so the design targets the
general case and treats cloud gaming as an application of it. Everything except cover badging is
use-case agnostic; badging is an opt-in extra.

Other cases the same machinery covers: local streaming (Moonlight/Sunshine, Steam Link),
emulator entries sharing a profile, modded vs vanilla variants, alternate launch configurations
(VR vs flat, different renderers or mod loaders), regional and multi-account entries, and simply
copying an entry that took effort to configure.

### Constraint

The add-on creates library entries directly through the Playnite SDK. No folder-scanner
workarounds, no generated `.exe` shims, no raw database edits.

## 2. Target platform

| | |
|---|---|
| Playnite | 10.x — developed against **10.56** (released 2026-05-26) |
| SDK | **PlayniteSDK 6.16.0** (published 2026-04-10) |
| Framework | `.NET Framework 4.6.2` — the SDK ships no other TFM |

The Toolbox `GenericPlugin` template still pins SDK 6.15.0 via `packages.config`; bump it after
generating.

Playnite 11 is a rewrite with documented API and model changes. Treat it as a later
compatibility phase (§19), not a first release target.

Key SDK behaviours this plan depends on are documented in [`sdk-notes.md`](sdk-notes.md). The
three that would break a naive implementation:

1. `Game.GetCopy()` **preserves `Id`** — `Games.Add()` throws without a fresh Guid.
2. `Add` returns **`void`**, not the added game.
3. Sharing a media path between games is **destructive** — Playnite physically deletes the file
   on remove or re-cover.

## 3. Product scope

**MVP**

- Right-click a game → `Duplicate entry...`
- Right-click a template game → `Create multiple copies...`
- Single duplicate: prompt for the new name
- Bulk: multi-line input, one non-empty line per new game
- Explicit copy rules per field group (§7)
- Per-clone physical artwork copies (§10)
- Creation via `Database.Games.Add`, buffered for bulk
- Progress dialog for bulk runs
- Result summary with created/skipped/error counts, an **Undo**, and auto-selection of the
  created entries

**Post-MVP**

- Rich WPF bulk dialog with preview grid, duplicate-name warnings, per-row status
- Optional automatic tag/source/platform creation
- Import names from `.txt` / `.csv`
- Saved copy presets

**Out of scope**

- Editing Playnite's raw database files
- Implementing a metadata provider
- Automatic metadata-download orchestration — no public SDK API exists (§9)
- Compiling launcher `.exe` files or relying on folder-scanner behaviour

## 4. Add-on type

A C# **`GenericPlugin`**.

Not a `LibraryPlugin` — nothing is imported from an external account. Not a `MetadataPlugin` —
no external metadata is supplied. A generic plugin gives context-menu commands, dialogs,
settings, and database writes, which is the whole surface needed.

## 5. UX

### Context menu

```
Right-click game
└── Duplicate Entry
    ├── Duplicate entry...
    └── Create multiple copies...
```

`MenuSection = "Duplicate Entry"`. Nesting deeper uses `|` as the separator
(`"Duplicate Entry|Advanced"`). **Do not prefix with `@`** — that's main-menu-only and
renders as a literal character in a game context menu.

Visibility:

- `Create multiple copies...` requires exactly one selected game (it needs a single template).
- `Duplicate entry...` may accept N selected games, duplicating each.
- `GetGameMenuItems` runs every time the menu opens — inspect the selection and return, nothing
  more. All work happens in the clicked action.

### Duplicate dialog

MVP uses Playnite's built-in prompt: `Dialogs.SelectString("New game name", "Duplicate game",
$"{original.Name} (Copy)")`. The `List<MessageBoxToggle>` overload can carry copy-rule
checkboxes if wanted.

Validation: name cannot be blank; warn if a game with that name already exists, but allow it on
confirm — Playnite itself permits duplicate titles.

### Bulk dialog

`Dialogs.CreateWindow(...)` — `SelectString` is single-line and cannot take a pasted list. The
window can be built in C# without XAML if keeping the XAML surface small is useful.

```
Template: Better xCloud Remote Play          Badge: (none) v

Game names:
[Halo Infinite
 Forza Horizon 5
 Gears 5]

[x] Copy launch actions
[x] Copy scripts
[x] Copy links
[x] Copy tags/categories/features
[x] Copy source/platforms
[ ] Copy cover/background/icon
[x] Reset playtime and last played
[x] Clear provider GameId
[ ] Add tag: (optional)

[Create] [Cancel]
```

Bulk defaults deliberately **clear** artwork and title-specific metadata so each entry can
receive its own from a metadata provider, and **copy** the fields that describe library
grouping.

### Result dialog

```
Created 12 games.
Skipped 1 blank line.
2 names already existed and were created anyway.

[Undo]  [Close]

Next: the created entries are selected — run Library > Download metadata...
```

## 6. Architecture

```
LibraryEntryDuplicator     entrypoint, menu registration, settings, command dispatch
GameCloneService               clone one/many, apply copy rules, reset identity, add to database
CopyRules                      field-group booleans, presets, validation
BulkNameParser                 parse/trim/dedupe lines, optional comments
ReferenceService               find-or-create source/tag/platform, resolve reference IDs
MediaService                   per-clone AddFile copies, clear, keep-icon-only
Dialogs                        DuplicateGameDialog, BulkCreateDialog, ResultDialog
Logging                        created games, skipped rows, exceptions
```

Keep all Playnite API calls in thin service methods and all clone field mapping in one place —
that's what makes the Playnite 11 migration (§19) tractable.

### Flow: single duplicate

User right-clicks → menu item returned → name prompt → `GameCloneService.CloneGame(template,
newName, rules)` → `Database.Games.Add(clone)` → result dialog.

### Flow: bulk

User right-clicks the template → bulk dialog → paste names → parser normalizes → preview with
warnings → Create → global progress dialog → one clone per valid name → buffered
`Games.Add(clones)` → summary with Undo → created entries selected in library view.

## 7. Data-copy rules

The central design decision: **do not blindly copy every field.** `Game.GetCopy()` is the
starting point, but it preserves identity, provider ownership, and play history — so the clone
service overwrites them explicitly.

### Always set fresh

| Field | Rule | Reason |
|---|---|---|
| `Id` | `Guid.NewGuid()` | **Hard precondition.** `GetCopy()` preserves `Id`, and `Add` throws `"Item {id} already exists."` Must be set *before* any `AddFile(..., clone.Id)` call, or artwork lands in the template's folder. |
| `Name` | User-provided | The point of the duplicate. |
| `PluginId` | `Guid.Empty` | Makes the clone a manual game — `IsCustomGame` derives from this. Without it, a library sync can overwrite or delete the clone. |
| `GameId` | `null` | Stop the clone impersonating the provider's game. |
| `IncludeLibraryPluginAction` | `false` | The copied explicit action is what should launch. |
| `PlayCount` | `0` | New entry, no history. |
| `Playtime` | `0` | Same. |
| `LastActivity` | `null` | Same. |
| Runtime flags | leave default | `IsRunning`, `IsLaunching` etc. are transient. |

`Added` and `Modified` need no handling — `GamesCollection.Add` stamps both to `DateTime.Now`,
overwriting anything set beforehand.

No manual deep-copy of `GameActions` is needed: `GetCopy()` already deep-copies `GameActions`,
`Links`, and `Roms` via each type's own `GetCopy()`. The `*Ids` lists are `.ToList()` copies of
immutable Guids, which is fine.

### Copy by default

| Group | Fields | Reason |
|---|---|---|
| Launch actions | `GameActions` (esp. `IsPlayAction`) | The core use case. |
| Launch context | `InstallDirectory`, `IsInstalled`, `OverrideInstallState` | Keeps the remote entry launchable. |
| Scripts | `PreScript`, `PostScript`, `GameStartedScript`, global script flags | Remote-play setup may depend on them. |
| Links | `Links` | Service links and notes. |
| Organization | `SourceId`, `PlatformIds`, `CategoryIds`, `TagIds` | Keeps entries grouped. |
| Sorting | `SortingName` | Single duplicate only, on request. |

### Copy optionally

| Group | Single default | Bulk default | Reason |
|---|---:|---:|---|
| Cover/background/icon | On | Off | Bulk wants game-specific artwork. |
| Description | On | Off | Title-specific. |
| Genres/features/series/developers/publishers | On | Off | Title-specific. |
| Age rating/release date/scores | On | Off | Title-specific. |
| Favorite/hidden/completion status | Off | Off | User state shouldn't be inherited. |
| Notes/manual | On | Off | Template instructions shouldn't spread. |
| ROMs/emulator data | Off | Off | Irrelevant to cloud play, risky elsewhere. |

### Never copy without explicit opt-in

Provider IDs, library-plugin ownership, playtime/play count/last played, install size and last
size scan date, runtime state, import-scanner metadata.

## 8. Remote Play preset

A named preset, `Remote Play Copies`:

- Copy launch actions in full
- Clear title-specific metadata and artwork
- Preserve or set platform/source/tag grouping
- Reset play history
- Mark installed/launchable if the template is
- Optionally add tag `Remote Play`

**Do not special-case `msedge_proxy.exe`.** The template's play action is the source of truth.
Copy actions with `GameAction.GetCopy()` rather than enumerating fields — it carries all 15,
including the easily-missed `AdditionalArguments`, `OverrideDefaultArgs`, `Script`,
`EmulatorId`, and `EmulatorProfileId`, and it won't silently drop fields added in a future SDK.

This generality is what makes the add-on useful beyond xCloud: Xbox Remote Play, GeForce NOW,
Moonlight/Sunshine, Steam Link, PlayStation Remote Play, emulator profile variants, modded game
variants.

## 9. Metadata

**MVP: no metadata provider, no scraping.** Set `Name` accurately, clear title-specific fields,
and let Playnite's built-in `Library > Download metadata...` run the user's configured
providers.

**There is no public SDK API to trigger a metadata download.** `IPlayniteAPI`, `IGameDatabase`,
`IMainViewAPI`, and `Plugin` contain nothing resembling `DownloadMetadata`.

What *is* available and ships in MVP: `IMainViewAPI.SelectGames(IEnumerable<Guid>)` and
`SwitchToLibraryView()`. After a bulk run, select the created entries and switch to the library
view, so the user is one menu click from the download instead of hunting for fifty new games.

### Name quality

Trim whitespace, drop blank lines, and **preserve punctuation** — providers match official
titles better with it (`Halo 3: ODST` beats `Halo 3 ODST`).

Future input syntax: `Display Name | Metadata Search Name`.

## 10. Media

`Icon`, `CoverImage`, and `BackgroundImage` hold database paths of the form
`{parentGuid}\{filename}`, resolved under `{DatabasePath}\files\` — **scoped per game Id**.
`BackgroundImage` may instead hold a raw HTTP URL.

### Sharing a media path is destructive

Copying the template's path string onto a clone creates a cross-owned reference Playnite does
not expect:

- `GamesCollection.Remove` calls `RemoveFile()` on all three fields — **deleting a clone
  deletes the template's artwork.**
- `GamesCollection.Update` calls `RemoveFile()` on the old path whenever the image changes —
  **re-covering one clone destroys the file others still point at.**

So "reuse template media" must be implemented as a **physical per-clone copy**. This is not an
optimization; it's the only correct implementation.

```csharp
// clone.Id must already be the NEW Guid
static string CopyMedia(IGameDatabaseAPI db, string dbPath, Guid newParentId)
{
    if (dbPath.IsNullOrEmpty()) return null;
    if (dbPath.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return dbPath;
    return db.AddFile(db.GetFullFilePath(dbPath), newParentId);
}
```

`AddFile(string, Guid)` and `GetFullFilePath(string)` are confirmed on `IGameDatabaseAPI`. Two
guards: `AddFile` throws `FileNotFoundException` on a missing path so it rejects URLs, and
`GetFullFilePath` is a naive `Path.Combine` that produces garbage for a URL.

### Media modes

1. **Reuse template media** — per-clone `AddFile` copy. Default for single duplicates.
2. **Clear media** — null all three. Default for bulk, ahead of metadata download.
3. **Keep icon only** — copy the icon (e.g. a cloud marker), clear cover and background.

Later: badge overlays generated into `GetPluginUserDataPath()` — never the install directory,
which extension updates replace.

## 11. API usage

```powershell
Toolbox.exe new GenericPlugin "Library Entry Duplicator" "C:\src\playnite_duplicate_addon\source"
```

### Menu

```csharp
public override IEnumerable<GameMenuItem> GetGameMenuItems(GetGameMenuItemsArgs args)
{
    if (args.Games?.Any() != true) yield break;

    yield return new GameMenuItem
    {
        Description = "Duplicate entry...",
        MenuSection = "Library Entry Duplicator",
        Action = a => DuplicateGames(a.Games)
    };

    if (args.Games.Count == 1)
    {
        yield return new GameMenuItem
        {
            Description = "Create multiple copies...",
            MenuSection = "Library Entry Duplicator",
            Action = a => BulkCreate(a.Games.First())
        };
    }
}
```

### Clone

```csharp
public Game CreateClone(Game template, string newName, CopyRules rules)
{
    var clone = template.GetCopy();

    clone.Id = Guid.NewGuid();          // REQUIRED — GetCopy preserves Id, Add would throw
    clone.Name = newName.Trim();

    ResetIdentity(clone, rules);        // PluginId = Guid.Empty, GameId = null
    ResetPlayHistory(clone, rules);
    ApplyMetadataRules(template, clone, rules);
    ApplyMediaRules(template, clone, rules);   // must run after Id is set
    ApplyActionRules(template, clone, rules);
    ApplyOrganizationRules(template, clone, rules);

    return clone;
}
```

### Add

```csharp
PlayniteApi.Database.Games.Add(clone);          // returns void, not Game

using (PlayniteApi.Database.Games.BufferedUpdate())
{
    PlayniteApi.Database.Games.Add(clones);     // IEnumerable<Game> overload
}
```

The `Add(string)` / `Add(List<string>)` overloads throw `NotSupportedException` on the Games
collection — only the `Game` and `IEnumerable<Game>` overloads work.

### Dialogs

`Dialogs.SelectString` (single duplicate), `Dialogs.CreateWindow` (bulk),
`Dialogs.ActivateGlobalProgress` (bulk run), `Dialogs.ShowMessage` /
`Dialogs.ShowErrorMessage` (results and errors). Signatures in
[`sdk-notes.md`](sdk-notes.md#dialogs).

### Settings

`LoadPluginSettings<T>()`, `SavePluginSettings<T>(settings)`, `GetPluginUserDataPath()` for
generated files and logs.

```csharp
public class DuplicatorSettings
{
    public CopyRules SingleDuplicateDefaults { get; set; }
    public CopyRules BulkRemoteDefaults { get; set; }
    public string DefaultRemotePlayTag { get; set; } = "Remote Play";
    public string DefaultRemotePlaySource { get; set; } = "Xbox Remote";
    public bool WarnWhenNameExists { get; set; } = true;
    public bool AllowDuplicateNames { get; set; } = true;
    public MediaMode BulkMediaMode { get; set; } = MediaMode.Clear;
}
```

## 12. Project structure

```
playnite_duplicate_addon/
├── LibraryEntryDuplicator.sln
├── source/LibraryEntryDuplicator/
│   ├── LibraryEntryDuplicator.csproj
│   ├── extension.yaml
│   ├── LibraryEntryDuplicator.cs
│   ├── Models/          CopyRules, CloneResult, BulkCreateRequest/Result, Settings
│   ├── Services/        GameCloneService, BulkNameParser, ReferenceService,
│   │                    MediaService, ValidationService
│   ├── UI/              DuplicateGameDialog, BulkCreateDialog, SettingsView
│   ├── Resources/icon.png
│   └── Properties/AssemblyInfo.cs
├── tests/LibraryEntryDuplicator.Tests/
├── build/package.ps1
├── docs/
├── README.md · CHANGELOG.md · LICENSE · .gitignore
```

Toolbox may generate something flatter — keep it if it's simpler, don't fight the template.
Keep `BulkNameParser` and `CopyRules` free of `PlayniteSDK` references so their tests stay
portable.

## 13. Extension manifest

```yaml
Id: RemotePlayDuplicator_<guid>   # kept stable across the rename — see extension.yaml
Name: Library Entry Duplicator
Author: Daniel Gomes
Version: 0.1.0
Module: LibraryEntryDuplicator.dll
Type: GenericPlugin
Icon: icon.png
Links:
  - Name: GitHub
    Url: https://github.com/dggomes/playnite_duplicate_addon
```

Required fields: `Id`, `Name`, `Author`, `Version`, `Module`, `Type`. `Version` must parse as a
.NET `System.Version`.

The manifest `Id` (a string) and the plugin class's `public override Guid Id` are **unrelated** —
Toolbox substitutes one generated Guid into both so they match by construction, but
`ExtensionFactory` never compares them. Matching is convention, not enforcement.

## 14. Phases

### Phase 0 — Environment

Generate the plugin with Toolbox; confirm it loads as a developer extension; confirm target
framework `net462`; bump PlayniteSDK to 6.16.0; add `.gitignore`, README, CHANGELOG, LICENSE;
write down the macOS↔Windows sync mechanism.

*Accepts when:* Playnite starts with the plugin loaded, it appears in the add-ons list, and an
empty menu section renders for a selected game.

### Phase 1 — Single duplicate

`Duplicate entry...`, name prompt, clone with identity resets, copied play actions, database
add, result dialog.

*Accepts when:* duplicating an xCloud template creates a working second entry with a different
`Id`, no inherited play history, and it survives a Playnite restart.

### Phase 2 — Copy rules and media

`CopyRules` model, field groups, media modes **including the per-clone `AddFile` copy (§10)**,
settings defaults, duplicate-name validation.

*Accepts when:* unit tests cover each rule group; single defaults copy media; bulk defaults
clear media and title metadata; **and the media safety test in §15 passes.**

### Phase 3 — Bulk MVP

`Create multiple copies...`, bulk dialog, parse and validate, one game per valid row, global
progress dialog, buffered add, summary, **Undo**, auto-select created entries.

*Accepts when:* 50 pasted names create 50 entries with identical launch actions and unique
`Id`s; blank lines are skipped; duplicate rows are warned; Undo removes exactly the created
entries and leaves the template untouched; Playnite stays responsive.

Undo is in MVP rather than deferred: the failure mode (a mistaken 100-name paste) is
front-loaded, and it makes the bulk tests safe to re-run. It's only safe because of the
per-clone media copies from Phase 2 — `Remove` deletes media files.

### Phase 4 — Organization helpers

Optional `Remote Play` tag, source override, platform override, via find-or-create against
Playnite's reference collections.

*Accepts when:* created games filter by source/tag; existing reference items are reused, not
duplicated; missing ones are created once.

### Phase 5 — Metadata workflow

Post-creation instructions, `SelectGames` + `SwitchToLibraryView`, README section.

*Accepts when:* the user can bulk-create and immediately run the built-in metadata download on
the pre-selected entries, matching on the new names.

### Phase 6 — Packaging

Release build, `.pext` via Toolbox, install instructions, release notes, clean-profile smoke
test.

*Accepts when:* the `.pext` installs, loads after restart, and both commands work from the
installed package.

### Phase 7 — Hardening

Exception handling around database writes, logging to plugin user-data, dry-run preview export,
Playnite 11 compatibility note.

*Accepts when:* a single-row failure doesn't corrupt already-created games, the summary
identifies failed rows, and logs carry enough context to debug launch-action copy problems.

## 15. Testing

### Unit

- **`BulkNameParser`** — trims, skips blanks, preserves punctuation, detects duplicate input rows
- **`CopyRules`** — single defaults, bulk defaults, media-mode behaviour
- **`GameCloneService`** — fresh `Id`, new `Name`, reset play history, cleared `GameId` and
  `PluginId`, media cleared in bulk mode, media copied in single mode

### Manual matrix

Back up the Playnite profile, or use a separate portable install.

| Scenario | Expected |
|---|---|
| Duplicate a manual xCloud game | New game launches the same Edge PWA command |
| Duplicate a normal installed `.exe` game | Manual clone appears and launches the copied action |
| Bulk-create 3 names | 3 entries, copied launch action |
| Bulk-create 100 names | All created, Playnite stable |
| Blank lines in input | Skipped |
| Title already exists | Warned; behaviour follows setting |
| Clear media mode | No cover/background/icon on new entries |
| Reuse media mode | New entries show the artwork |
| Undo after bulk | Exactly the created entries removed |
| Metadata download after creation | Providers populate title-specific media and details |
| Restart Playnite | Created entries persist |

### Media safety — the test that matters most

1. Duplicate a game with *reuse template media*.
2. **Delete the clone.** The template must still have its cover.
3. Re-cover the clone. The template must still have its cover.
4. Inspect `%AppData%\Playnite\library\files\` — clone and template own **separate** Guid
   folders.

All four pass only if each clone got its own physical file via `AddFile`. A shared path
silently destroys the user's artwork.

### Identity safety

Clone a Steam/GOG/Xbox-imported game with default rules, run a library update, confirm the
clone is neither removed nor overwritten. This validates `PluginId = Guid.Empty`.

### Launch

Confirm the copied `Path` points at `msedge_proxy.exe`, `Arguments` carry the PWA app ID and
Xbox URL, `WorkingDir` matches, and tracking behaves at least as well as the template. Watch
for relative paths in the template — the clone inherits them.

## 16. Risks

| Risk | Impact | Mitigation |
|---|---|---|
| **Shared media path** | Deleting or re-covering one entry destroys another's artwork | Per-clone `AddFile` copy — mandatory, not optional (§10) |
| **`GetCopy()` preserves `Id`** | Every create throws | `Guid.NewGuid()` before add and before `AddFile` |
| Copying `PluginId`/`GameId` | Clone claimed or deleted by another integration on sync | Default to manual-safe reset; expert opt-in only |
| No public metadata-download API | Automation would be unstable | MVP uses the built-in flow; only `SelectGames` is automated |
| Playnite 11 API changes | Migration cost | Isolate SDK calls behind services; target 10.x first |
| Large bulk run freezes UI | Poor UX | Global progress dialog + buffered updates |
| User creates unwanted entries | Library clutter | Preview before create; Undo in the result dialog |
| Extension update deletes generated files | Lost assets | Store under `GetPluginUserDataPath()`, never the install dir |
| Copied scripts carry machine-specific behaviour | Surprise launch side effects | Copy by default but expose the checkbox and warn in preview |

## 17. Packaging

See [`development.md`](development.md#packaging) for commands and the release checklist.

Add-on database submission, later: icon, screenshots/GIF, short description, versioned package
URL, changelog, target Playnite/API version.

## 18. Documentation

README covers what it does, installation, both quick starts, the xCloud setup example,
recommended copy settings, the metadata step, media modes, profile backup, and troubleshooting.

CHANGELOG calls out **default copy-rule changes explicitly** — they silently change what
created entries look like.

## 19. Playnite 11 watchlist

Not an MVP concern. Known changes: `InitializeAsync` / `OnApplicationStartupAsync`; library
object IDs moving from `Guid` to `string`; notes/descriptions/scripts moving to on-demand
collections; plugin ID becoming a single manifest string; configurable menu ordering; a
background task API; PowerShell extension support removed.

Strategy: keep SDK calls behind service interfaces, keep clone field mapping in one place,
avoid scattering model field assignment through UI code. Open a Playnite 11 branch only when
its SDK is public and testable.

## 20. Backlog

Import names from `.txt`/`.csv` · preview grid with editable display and search names ·
`Name | Search Name | Sort Name` syntax · copy preset manager · export created IDs ·
auto-create a filter preset for remote-play entries · cloud badge generator · per-service
presets (xCloud, Xbox Remote Play, GeForce NOW, Moonlight, Steam Link, PS Remote Play) ·
clone/template relationship panel · detect broken copied launch actions · batch-update existing
clones from a template · Playnite 11 background task APIs.

## 21. MVP acceptance

- Loads as a Playnite 10.x generic plugin
- Both context-menu commands present
- Single duplicate creates a game with fresh identity and copied launch action
- Bulk creates one game per pasted line
- Bulk defaults clear media and title-specific metadata
- Reused media is physically copied per clone — deleting one entry can't damage another
- New games launch the same remote-play command as the template
- No inherited playtime, play count, or last played
- Clear summary with working Undo; created entries auto-selected
- Packages as `.pext`
- README explains the metadata step

## 22. Build order

1. Toolbox scaffold and dev-extension load
2. Context menu shell
3. Safe clone service — identity resets first
4. Ship single duplicate
5. Copy rules, media modes (including per-clone `AddFile`), settings
6. Bulk parser and dialog
7. Progress, summary, Undo, auto-select
8. Organization helpers
9. Tests and the manual matrix
10. Package `.pext`

This gets something useful working early while keeping the risky parts — media handling and
anything resembling metadata automation — controlled.
