# Library Entry Duplicator

A [Playnite](https://playnite.link) add-on that duplicates library entries — one at a time, or
fifty at once from a single template — then optionally fills in their metadata and badges
their covers.

> **Status: v0.8.2 preview.** Builds clean with 146 passing unit tests. Being actively tested
> in a real Playnite install; treat anything unverified as unverified. Progress is tracked in
> the [implementation issue](https://github.com/dggomes/playnite_duplicate_addon/issues/1).

---

## Why this exists

I built this to solve a specific problem of my own, and it remains my primary use for it.

Cloud gaming services have no Playnite library integration. You end up with a single entry
called something like *"Better xCloud"* that launches a browser, and no way to see the games
you actually play. The usual workarounds are to hand-create an entry per game — retyping the
same `msedge_proxy.exe --app-id=... --app-url=...` command every time — or to build a folder of
dummy `.exe` files and point Playnite's scanner at it.

I wanted one template entry to become fifty proper-looking games, each with its own name,
artwork and metadata, all launching the same remote-play command. And I wanted the covers to
carry a small badge marking them as streamed rather than installed.

**But that turned out to be one instance of a much more general problem:** *one launch
configuration, many library entries.* So the add-on is built around that shape instead, and the
cloud-gaming workflow is just the case I happen to run. Nothing in the core is specific to it —
the cover badging is an opt-in extra, and everything else works the same whatever your template
launches.

## What it's useful for

Anywhere one launch configuration should appear as several library entries:

- **Cloud gaming** — Xbox Cloud Gaming / Better xCloud, GeForce NOW, PlayStation Remote Play,
  Amazon Luna: one browser or PWA command, many games. All four have badges included.
- **Local streaming** — Moonlight / Sunshine, Steam Link
- **Emulators** — one emulator profile, many ROMs; or the same game under different cores
- **Modded and vanilla variants** of the same game, side by side
- **Different launch configurations** — VR vs flat, different renderers, different mod loaders,
  DLC-specific shortcuts
- **Regional or multi-account entries** that share an executable
- Or simply **copying an entry you spent time configuring** so you don't set it up twice

## How it works

```
Right-click a game
└── Duplicate Entry
    ├── Duplicate entry...
    ├── Create multiple copies...
    ├── Download metadata and badge covers
    ├── Apply cover badges
    ├── Switch badge platform...
    └── Advanced
        └── Regenerate cover badges
```

Entries are created directly through the Playnite SDK — no folder scanners, no generated `.exe`
shims, no editing Playnite's database files.

### Duplicate one or more entries

`Duplicate entry...` opens the same row-based dialog as bulk creation, with the first row
prefilled `Name (Copy)`. Edit it, add rows for more copies, and hit Create — so one, three or
fifty copies are the same single trip through the menu.

Each copy keeps the original's launch action but gets a fresh identity and no play history.

If you give the copies **different names**, the add-on treats them as distinct games: it clears
the template's description and artwork so each can receive its own metadata, and asks whether
you want cover badges. A copy that keeps the template's exact name is treated as a straight
duplicate and inherits everything.

### Create many at once

1. Get **one** entry working — the right launch command, confirmed to actually launch.
2. Right-click it → `Duplicate Entry` → `Create multiple copies...`
3. Fill in a row per entry: a name, and optionally a **badge** (Xbox, PlayStation,
   GeForce NOW, Amazon Luna, or none).
   Typing in the last row adds another, or use `Paste list...` to fill rows from a pasted
   block. `Set all badges to first` applies row one's choice to everything.
4. Review the copy rules. By default copies inherit **only the launch settings** — the launch
   action and install directory/state. Everything else describes the template's own title, so
   it's cleared and filled in per entry by the metadata download. Tick anything back on that
   you do want carried over.
5. **Create.**

A batch can mix platforms freely — an Xbox row and a PlayStation row in the same run each get
the right badge, because the choice is recorded per entry.

**Back up your Playnite profile before your first large run** — `Settings > Backup`.

### What happens after creation

By default, a run continues into two more steps:

1. **Metadata download** — uses whichever metadata extensions you already have installed (IGDB
   or otherwise). No API key of its own and no second metadata client. Only empty fields are
   filled, so curated entries are left alone, and existing tags survive a provider that also
   supplies tags.
2. **Cover badging** — *only if you asked for it.* Runs after metadata because it needs a
   downloaded cover to composite onto.

Both are toggleable in settings. Turn them off and the created entries are simply selected for
you, ready to run `Library > Download metadata...` yourself.

The result dialog reports what each step managed. Anything that couldn't be done is listed
rather than silently skipped, and there's an **Undo** that removes exactly what the run created.

### Re-running the finishing steps

The two steps are order-dependent: badging needs a cover, so if metadata didn't produce one at
creation time, badging correctly skips.

Select the entries and choose **`Download metadata and badge covers`** to pick both up
afterwards, without recreating anything. Use it when metadata found no match first time, a
provider was down, or you had the automatic steps switched off.

It offers two modes:

- **Automatic** — matches on the entry name, as creation does
- **Choose each match** — steps through entries one at a time, letting you correct the search
  title and pick the right result. Use this for ambiguous titles: searching "Avatar" will
  otherwise happily match the wrong game. The search title is separate from the entry name, so
  correcting it doesn't rename anything.

`Apply cover badges` does the badge step alone, for entries that already have covers.

If a run finds no metadata, `%AppData%\Playnite\playnite.log` says why — the add-on logs which
providers it found and what each entry returned.

## Cover badges (optional)

This is the one cloud-gaming-specific feature, and it's entirely opt-in. It composites a
service badge into the bottom-right of a downloaded cover, so streamed entries are visually
distinct from installed ones.

Badges ship for **Xbox**, **PlayStation**, **GeForce NOW** and **Amazon Luna**. Each entry
picks its own, so one batch can mix services freely.

Pick a platform per row when creating, or select entries later and choose `Apply cover badges`.

**`Switch badge platform...`** moves entries between services, or removes the badge and
restores the original cover. Switching always composites from the preserved unbadged
original, so it *replaces* the badge rather than stacking a second one on top.

Badged entries are automatically tagged **`Remote Play`**, so they're easy to filter. The tag
name is configurable in settings and blank disables it; an optional second tag names the
service (`Xbox Remote Play`, `PlayStation Remote Play`). Entries without a badge are never
tagged.

- **It won't double-badge.** Running it twice is a no-op. The unbadged original is kept in the
  add-on's user-data folder, so `Regenerate cover badges` and platform switching always
  composite from clean artwork rather than stacking a second badge.
- **Replacing a cover works as you'd expect.** Download better artwork for an already-badged
  entry and badge it again — the new cover gets the badge, and becomes the original that future
  switches composite from.
- **It handles any cover size.** Badge geometry is authored for an 810×1080 canvas; other
  sizes get the badge scaled by cover width, preserving its aspect ratio and bottom-right
  anchoring. Metadata providers return a real spread of sizes, so this is the default. Switch
  the fit policy to *strict* in settings to badge only exact-size covers.
- **Failures are per-entry and non-destructive.** An entry whose cover can't be processed keeps
  the cover it had; the run continues.

Badge artwork ships with the add-on, and you can point at your own PNGs in settings. The
bundled images carry third-party trademarks — see
[Trademarks and affiliation](#trademarks-and-affiliation).

## Requirements

| | |
|---|---|
| Playnite | 10.x — **must ship SDK 6.16 or newer**; older builds refuse to load the add-on |
| Runtime | .NET Framework 4.6.2 |
| OS | Windows (Playnite is Windows-only) |

Playnite 11 support is a later compatibility phase — see the plan's §19.

## Installation

Download the `.pext` from [Releases](https://github.com/dggomes/playnite_duplicate_addon/releases),
drag it onto the Playnite window (or `Add-ons > Install from file`), and restart.

> **Upgrading from 0.2.0 or earlier: uninstall the old add-on first.** The extension Id changed
> in 0.3.0, so Playnite treats 0.3.0 as a separate extension and would otherwise show both with
> duplicate menu entries.

To build from source instead:

```bash
dotnet build source/LibraryEntryDuplicator -c Release
```

Then point Playnite at `source/LibraryEntryDuplicator/bin/Release` via
`Settings > For developers > External extensions`, and restart.

Building and testing work on macOS and Linux too; only running Playnite needs Windows. See
[`docs/development.md`](docs/development.md).

## Documentation

| Document | What's in it |
|---|---|
| [`docs/implementation-plan.md`](docs/implementation-plan.md) | Full design: scope, architecture, copy rules, phases, testing, risks |
| [`docs/development.md`](docs/development.md) | Build environment, dev loop, packaging |
| [`docs/sdk-notes.md`](docs/sdk-notes.md) | Verified Playnite SDK behaviour and the gotchas that shaped the design |
| [`NOTICE.md`](NOTICE.md) | Affiliation, trademarks, third-party assets |
| [`CONTRIBUTING.md`](CONTRIBUTING.md) | How to contribute |
| [`CHANGELOG.md`](CHANGELOG.md) | Release history |

## Troubleshooting

**"Extension failed to load properly."** Your Playnite ships an older SDK than the add-on was
built against — Playnite refuses any plugin referencing a newer SDK than its own. Update
Playnite. `%AppData%\Playnite\playnite.log` confirms it: *"Plugin doesn't support current
version of Playnite SDK"*.

**A created entry doesn't launch.** Compare its play action against the template — `Path`,
`Arguments` and `WorkingDir` in particular. Relative paths are inherited as-is; make them
absolute.

**Metadata downloaded the wrong artwork.** Edit the entry's name to the exact official title
and re-run. Punctuation matters to most providers — `Halo 3: ODST` beats `Halo 3 ODST`.

**Every entry shows the same cover.** The run used *reuse artwork* rather than *clear*. Clear
the artwork on the created entries and re-run the metadata download.

**Entries disappeared after a library update.** The copies were left owned by the library
plugin that imported the template. Recreate them with the default copy rules, which detach
copies from the source integration.

**Covers were skipped during badging.** They weren't 810×1080. Either switch the fit policy to
*proportional* in settings, or leave them unbadged.

## Contributing

Issues and pull requests welcome — see [`CONTRIBUTING.md`](CONTRIBUTING.md). Because Playnite is
Windows-only, any change touching the SDK needs manual verification in a real profile.

## License

Source code is [MIT licensed](LICENSE) © 2026 Daniel Gomes.

## Trademarks and affiliation

**This is an independent, unofficial community project.** It is not affiliated with, authorised
by, endorsed by, or connected to Playnite, Microsoft (Xbox, Xbox Cloud Gaming), Sony
Interactive Entertainment (PlayStation), NVIDIA (GeForce NOW), Valve (Steam), Better xCloud,
Moonlight, or any other platform, storefront or metadata provider.

All product names, logos and brands are the property of their respective owners, and are used
here **only** to describe what this add-on interoperates with.

The bundled Xbox, PlayStation, GeForce NOW and Amazon Luna badge images incorporate
third-party trademarks and are **not** covered by this project's MIT licence — see [`NOTICE.md`](NOTICE.md) before
redistributing or forking. You can point the add-on at your own badge images instead; nothing
depends on the shipped files.
