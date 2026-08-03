# Remote Play Duplicator

A [Playnite](https://playnite.link) add-on that duplicates a game entry, and bulk-creates many
library entries from a single template — so one cloud-gaming launch command can become fifty
proper-looking games in your library.

> **Status: v1 code complete, awaiting hardware verification.**
> Builds clean and all 45 unit tests pass — but it has **not yet been run inside Playnite**,
> because that needs Windows. Treat it as untested until someone confirms the
> [manual checks](docs/implementation-plan.md#15-testing). Progress is tracked in the
> [implementation issue](https://github.com/dggomes/playnite_duplicate_addon/issues/1).

---

## The problem

Cloud gaming services don't have a Playnite library integration. You end up with one entry
called something like *"Better xCloud"* that launches a browser, and no way to see the games
you actually play.

The usual workaround is to hand-create a Playnite entry per game, retyping the same
`msedge_proxy.exe --app-id=... --app-url=...` command every time — or to build a folder of dummy
`.exe` files and point Playnite's scanner at it.

## What this does

Right-click your one template entry, paste a list of game names, and get one real Playnite
entry per name. Every entry launches the same remote-play command; each one has its own name,
its own artwork, and its own metadata.

```
Right-click "Better xCloud Remote Play"
└── Remote Play Duplicator
    ├── Duplicate game...
    └── Create remote-play copies...
```

Paste:

```
Halo Infinite
Forza Horizon 5
Gears 5
```

Get three entries that each launch xCloud, ready for Playnite's built-in
`Library > Download metadata...` to fill in covers and descriptions.

Entries are created directly through the Playnite SDK — no folder scanners, no generated
`.exe` shims, no editing Playnite's database files.

### Not just xCloud

Nothing in the add-on is specific to Microsoft Edge or xCloud. It copies whatever launch
action the template has, so it works equally for:

- Xbox Remote Play / Xbox Cloud Gaming
- GeForce NOW browser and PWA entries
- Moonlight / Sunshine
- Steam Link
- PlayStation Remote Play
- Emulator profile variants and modded game variants

## Features

**Implemented**

- `Duplicate game...` — clone one entry under a new name, or several at once
- `Create remote-play copies...` — paste a list, get one entry per line
- Explicit, configurable copy rules per field group (actions, scripts, links, organization, media, metadata)
- Safe-by-default identity handling: clones become manual games and are never claimed by the
  library plugin that owned the template
- Per-clone artwork copies, so deleting or re-covering one entry can't damage another
- Progress dialog and result summary for bulk runs, with **Undo**
- Created entries are auto-selected in the library view, ready for metadata download
- Optional auto-tagging and source/platform overrides, reusing existing library objects
- **Remote Play cover badges** — composite an Xbox or PlayStation badge onto downloaded
  covers, idempotently and without ever touching the template's artwork

**Later**

- Preview grid with editable display names and metadata search names
- `Name | Search Name | Sort Name` input syntax
- Import names from `.txt` / `.csv`
- Saved copy presets, per-service (xCloud, GFN, Moonlight, …)
- Optional "cloud" badge overlay on downloaded covers

See [`docs/implementation-plan.md`](docs/implementation-plan.md) §20 for the full backlog.

## Requirements

| | |
|---|---|
| Playnite | 10.x (developed against 10.56) |
| SDK | PlayniteSDK 6.16.0 |
| Runtime | .NET Framework 4.6.2 |
| OS | Windows (Playnite is Windows-only) |

Playnite 11 support is a later compatibility phase — see plan §19.

## Installation

No `.pext` has been published yet. To run it today, build from source on Windows:

```bash
dotnet build source/RemotePlayDuplicator -c Release
```

Then in Playnite: `Settings > For developers > External extensions` → add
`source/RemotePlayDuplicator/bin/Release` → restart Playnite.

Building and testing work on macOS and Linux too; only running Playnite needs Windows. See
[`docs/development.md`](docs/development.md).

Once there is a release: download the `.pext`, drag it onto the Playnite window (or
`Add-ons > Install from file`), restart.

## Usage

### Duplicate one or more games

Right-click a game → `Remote Play Duplicator` → `Duplicate game...`, then type names one at a
time. It keeps asking until you hit Cancel, so making several copies from one template is a
single trip through the menu.

Each clone keeps the original's launch action but gets a fresh identity and no play history.

If you give the copies **different names** — the usual case for a cloud-gaming template — the
add-on treats them as distinct games: it asks whether to badge them, clears the template's
description and artwork, and then downloads their own metadata. A copy that keeps the
template's exact name is treated as a straight duplicate and inherits everything.

### Bulk-create remote-play entries

1. Set up **one** working entry for your cloud service — get its launch command right and
   confirm it actually launches.
2. Right-click it → `Remote Play Duplicator` → `Create remote-play copies...`.
3. Paste one game name per line.
4. Review the copy rules. The bulk defaults deliberately **clear artwork and title-specific
   metadata**, so each new entry can receive its own from a metadata provider.
5. Pick a **Remote Play badge** platform if you want one (see below).
6. Click **Create**.

Metadata and badges are then applied automatically — see below. Both steps can be turned off
in settings, in which case the created entries are simply selected for you to run
`Library > Download metadata...` yourself.

### What happens after creation

By default, a create run continues straight into two more steps:

1. **Metadata download.** Uses whichever metadata extensions you have installed — IGDB or
   otherwise. No API key of its own, no second metadata client. Only fields that are still
   empty get filled, so curated entries are left alone, and your `Remote Play` tag survives a
   provider that also supplies tags.
2. **Cover badging.** Runs after metadata, because it needs a downloaded cover to composite
   onto. Only runs when a Remote Play platform was chosen.

The result dialog reports what each step managed. Anything that couldn't be done — no metadata
match, a cover that arrived in an unexpected size — is listed rather than silently skipped.

### Apply Remote Play cover badges manually

You can also badge at any time: select entries and choose
`Remote Play Duplicator > Apply Remote Play cover badges`. Each cover gets the platform badge
composited into its bottom-right corner and saved as artwork owned by that entry.

The badge platform is remembered from creation. If you badge games the add-on didn't create,
it asks which badge to use.

A few deliberate behaviours:

- **It won't double-badge.** Running it twice is a no-op. The unbadged original is kept in the
  plugin's user-data folder, so `Advanced > Regenerate Remote Play cover badges` always
  composites from the clean original rather than stacking a second badge.
- **It won't guess at unfamiliar covers.** Badge geometry is defined against an 810×1080
  canvas. Other sizes are skipped and reported, unless you switch the fit policy to
  *proportional* in settings, which scales the badge by the cover's width.
- **Failures are per-game and non-destructive.** A game whose cover can't be processed keeps
  the cover it had; the run continues and reports what was skipped and why.

Badge artwork ships with the add-on. You can point at your own PNGs in settings — the shipped
ones are 261×282 with transparency. The bundled images carry third-party trademarks; see
[Trademarks and affiliation](#trademarks-and-affiliation).

**Back up your Playnite profile before your first large bulk run.** `Playnite > Settings >
Backup`.

## Documentation

| Document | What's in it |
|---|---|
| [`docs/implementation-plan.md`](docs/implementation-plan.md) | Full design: scope, architecture, copy rules, phases, testing, risks |
| [`docs/development.md`](docs/development.md) | Build environment, dev loop, packaging |
| [`docs/sdk-notes.md`](docs/sdk-notes.md) | Verified Playnite SDK behaviour and the gotchas that shaped the design |
| [`CONTRIBUTING.md`](CONTRIBUTING.md) | How to contribute |
| [`CHANGELOG.md`](CHANGELOG.md) | Release history |

## Troubleshooting

**A created game doesn't launch.** Compare its play action against the template — `Path`,
`Arguments`, and `WorkingDir` in particular. If the template uses a relative path, the clone
inherits it; make it absolute.

**Metadata downloaded the wrong artwork.** Edit the entry's name to the exact official title
and re-run the metadata download. Punctuation matters to most providers — `Halo 3: ODST`
matches better than `Halo 3 ODST`.

**Every entry shows the same cover.** The run used *reuse template media* instead of *clear
media*. Clear the artwork on the created entries and re-run metadata download.

**Entries disappeared after a library update.** The clones were left owned by the library
plugin that imported the template. Recreate them with the default manual-safe copy rules,
which detach clones from the source integration.

## Contributing

Issues and pull requests welcome — see [`CONTRIBUTING.md`](CONTRIBUTING.md). Because Playnite
is Windows-only, any change touching the SDK needs to be manually verified in a real Playnite
profile; the plan's §15 test matrix is the checklist.

## License

Source code is [MIT licensed](LICENSE) © 2026 Daniel Gomes.

## Trademarks and affiliation

**This is an independent, unofficial community project.** It is not affiliated with,
authorised by, endorsed by, or connected to Playnite, Microsoft (Xbox, Xbox Cloud Gaming),
Sony Interactive Entertainment (PlayStation), NVIDIA (GeForce NOW), Valve (Steam), Better
xCloud, Moonlight, or any other platform, storefront or metadata provider.

All product names, logos and brands are the property of their respective owners, and are used
here **only** to describe what this add-on interoperates with.

The bundled Xbox and PlayStation badge images incorporate third-party trademarks and are
**not** covered by this project's MIT licence — see [`NOTICE.md`](NOTICE.md) before
redistributing or forking. You can point the add-on at your own badge images instead; nothing
depends on the shipped files.
