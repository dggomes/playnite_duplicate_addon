# Development

## What runs where

**Playnite itself is Windows-only**, so the add-on can only be *run and tested* on Windows.
But the project is deliberately built so that most of the loop works anywhere:

| | Windows | macOS / Linux |
|---|---|---|
| `dotnet build` the plugin | ✅ | ✅ |
| `dotnet test` the unit tests | ✅ | ✅ |
| Load in Playnite, click menus, create games | ✅ | ❌ |
| `Toolbox.exe pack` a `.pext` | ✅ | ❌ |

Two deliberate choices buy that:

- **The project is SDK-style, not the legacy Toolbox template.** It uses `PackageReference` and
  `Microsoft.NETFramework.ReferenceAssemblies`, so `net462` compiles without the Windows
  targeting pack.
- **There is no XAML.** All UI is constructed in C#. XAML markup compilation for .NET Framework
  WPF needs `PresentationBuildTasks`, which ships only on Windows — writing the windows by hand
  costs some verbosity and buys a build that works everywhere. Playnite's theme still applies,
  because the windows come from `IDialogsFactory.CreateWindow` and controls inherit the active
  theme's styles for their base types.

What still can't be checked off-Windows: anything requiring a running Playnite. Menu
registration, dialogs actually rendering, database writes, media file handling, and launch
behaviour are all Windows-side, and so is the `.pext`.

## Building

Any platform, from the repo root:

```bash
dotnet build source/LibraryEntryDuplicator -c Release
dotnet test tests/LibraryEntryDuplicator.Tests
```

Release output lands in `source/LibraryEntryDuplicator/bin/Release/` and contains exactly what
Playnite wants — `LibraryEntryDuplicator.dll`, `extension.yaml`, `icon.png`. `Playnite.SDK.dll`
is deliberately *not* copied there (`ExcludeAssets="runtime"` in the csproj): Playnite already
has the SDK loaded, and shipping a second copy invites version conflicts.

## Windows setup

1. **Playnite** — install the desktop app. Note its install directory; `Toolbox.exe` lives there.
2. **IDE** — Visual Studio 2022 (Community is fine) or JetBrains Rider.
   Playnite's docs explicitly warn against VS Code: its C# tooling only supports .NET 5+.
3. **.NET Framework 4.6.2 targeting pack** — in the VS installer, under Individual Components.
   Not strictly required (the reference-assemblies package covers compilation) but it's what
   the IDEs expect.
4. **Git** — for the repo.

## Dev loop

1. Build (Debug is fine).
2. In Playnite: `Settings > For developers > External extensions` → add the build output
   folder (the one containing `extension.yaml` and the built `.dll`).
3. Restart Playnite.
4. Repeat. Playnite loads extensions at startup, so every code change needs a restart.

Register the folder once; subsequent builds are picked up on the next restart.

### Logs

Playnite writes to `%AppData%\Playnite\playnite.log`. Extension load failures and unhandled
exceptions from menu actions land there — it's the first place to look when a menu item does
nothing.

Use the SDK logger rather than `Console`:

```csharp
private static readonly ILogger logger = LogManager.GetLogger();
```

Plugin-generated files (logs, exported IDs, generated media) go under `GetPluginUserDataPath()`,
never the install directory — extension install and update **replace** the install directory.

## Testing

```bash
dotnet test tests/LibraryEntryDuplicator.Tests
```

The unit-testable surface is the pure logic: `BulkNameParser`, `CopyRules`, and
`GameCloneService`'s field mapping.

The test project targets **net8.0**, not net462. The SDK's model types (`Game`, `GameAction`,
`Link`) are plain POCOs that load fine on modern .NET, so the tests run on macOS and Linux as
well as Windows — worth far more than matching the plugin's TFM. It compiles the units under
test directly via `<Compile Include>` rather than referencing the net462 plugin assembly,
which would drag in WPF. `GameCloneService` takes `IMediaStore` and `IReferenceResolver`
precisely so it can be exercised without a Playnite runtime.

Everything else — menus, dialogs, database writes, launch behaviour — is manual. The plan's
§15 test matrix is the checklist. Two runs matter most:

- **Media safety.** Duplicate a game with *reuse template media*, delete the clone, confirm the
  template still has its cover. Then re-cover the clone and check the template again. Both pass
  only if each clone got its own physical file via `AddFile`. Inspect
  `%AppData%\Playnite\library\files\` — clone and template must own separate Guid folders.
- **Identity safety.** Clone a Steam/GOG/Xbox-imported game, run a library update, confirm the
  clone survives and isn't claimed by that integration.

**Back up your Playnite profile before testing bulk operations** (`Settings > Backup`), or work
in a separate portable Playnite install.

## Packaging

```powershell
& "$env:LOCALAPPDATA\Playnite\Toolbox.exe" pack "C:\src\playnite-library-entry-duplicator\source\LibraryEntryDuplicator\bin\Release" "C:\src\playnite-library-entry-duplicator\dist"
```

Produces `LibraryEntryDuplicator_0_3_0.pext`. Confirm the exact folder Toolbox expects after
generating — it wants the directory containing `extension.yaml` and the built assembly.

Attach **both** the `.pext` and the `.zip` to the release. They are byte-identical — a `.pext`
is a zip — but browsers frequently block or corrupt the unrecognised extension, and a blocked
download is indistinguishable from a broken release. Publish the SHA256 so anyone can tell
which they hit.

Release checklist:

- [ ] Build Release configuration
- [ ] Pack `.pext` (the script also emits a `.zip` copy and prints the SHA256)
- [ ] Install into a clean Playnite profile
- [ ] Verify both context-menu commands
- [ ] Verify single duplicate and bulk workflows
- [ ] Restart Playnite, confirm entries persist
- [ ] Uninstall, confirm no broken Playnite state
- [ ] Update `CHANGELOG.md`
- [ ] Attach **both** the `.pext` and `.zip` to the GitHub release, with the SHA256 in the notes

## Authoring from macOS or Linux

Build and test work natively (see [What runs where](#what-runs-where)). Only the Playnite
run and the `.pext` need Windows, so the loop is:

1. Write code, `dotnet build`, `dotnet test` locally.
2. Push; pull on the Windows box.
3. Build there, restart Playnite, click through the change.

A Windows VM on the same machine works just as well as a second box. If you use a shared
folder instead of git, watch for line endings and for `bin`/`obj` being written by both sides.

Nothing here needs Visual Studio — the .NET SDK alone is enough to build and test. Get it from
[dot.net](https://dot.net), or without touching system directories:

```bash
curl -sSL https://dot.net/v1/dotnet-install.sh | bash -s -- --channel 8.0 --install-dir "$HOME/.dotnet"
export PATH="$HOME/.dotnet:$PATH"
```

## Cover badging

The image pipeline is split so that almost all of it is testable off-Windows:

| Piece | Platform | Tested |
|---|---|---|
| `CoverBadgeGeometry` — placement maths | any | ✅ unit |
| `AlphaCompositor` — source-over blend on BGRA buffers | any | ✅ unit |
| `CoverBadgeService` — ordering, idempotency, rollback | any | ✅ unit, with fakes |
| `SystemDrawingImageCodec` — decode/encode/resample | Windows | ❌ manual |

Only the codec touches GDI+. Everything above it works on plain `RawImage` byte buffers.

`AlphaCompositor` was cross-validated against **Pillow** — the library the issue's original
proof-of-concept used. Compositing the real 261×282 Xbox badge onto an 810×1080 gradient and
comparing all 3,499,200 bytes against `Image.alpha_composite` gives a **byte-for-byte identical
result**, max delta 0. If you change the blend maths, re-run that check rather than trusting
the unit tests alone:

```python
cover.alpha_composite(badge, (518, 768))   # the reference this must match
```

Two invariants worth preserving if you touch `CoverBadgeService`:

- **Nothing about the game is mutated until the derived JPEG is written and added to the
  database.** Any earlier failure must leave the existing cover exactly as it was.
- **The pristine original is preserved before the cover is replaced.** Playnite deletes the
  previously referenced file the instant `CoverImage` changes, and regeneration must composite
  from the clean original or it stacks a second badge.

## Project layout notes

`GameCloneService` holds **all** clone field mapping, in one place. That's deliberate on two
counts: it's the only code that has to know which fields are unsafe to inherit, and it's what
makes the Playnite 11 migration tractable. Resist spreading `Game` field assignment into the
UI.

Playnite API calls live behind thin abstractions — `IMediaStore` for artwork,
`IReferenceResolver` for tags/sources/platforms — for the same reason, plus it's what lets the
clone service be unit-tested at all.

## Playnite 11

Don't design for it yet, but keep the migration cheap. Known changes from the
[dev docs](https://api.playnite.link/docs/wpfdevel11/manual/plugins.html):

- `InitializeAsync` / `OnApplicationStartupAsync` initialization
- Library object IDs move from `Guid` to `string`
- Notes, descriptions, and scripts move into separate on-demand collections
- Plugin ID becomes a single manifest string
- Menu ordering becomes configurable
- A background task API arrives (useful for metadata work)
- PowerShell extension support is removed

Migration strategy: keep SDK calls behind service interfaces, keep all clone field mapping in
one place, and don't scatter direct model field assignment through UI code. Open a Playnite 11
branch only when its SDK is public and stable enough to test against.
