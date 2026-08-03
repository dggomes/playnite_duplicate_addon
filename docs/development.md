# Development

## The constraint that shapes everything

**Playnite is Windows-only, and so is its toolchain.** Toolbox.exe is a .NET Framework 4.6.2
Windows executable that depends on Playnite core. XAML markup compilation for .NET Framework
WPF requires `PresentationBuildTasks`, which ships only with the Windows targeting pack.

Consequently: **every acceptance criterion in the implementation plan is verified on Windows.**
Nothing in the §14 phase gates can be checked from macOS or Linux. Plan for this rather than
discovering it at Phase 0.

## Windows setup

1. **Playnite** — install the desktop app. Note its install directory; `Toolbox.exe` lives there.
2. **IDE** — Visual Studio 2022 (Community is fine) or JetBrains Rider.
   Playnite's docs explicitly warn against VS Code: its C# tooling only supports .NET 5+.
3. **.NET Framework 4.6.2 targeting pack** — in the VS installer, under Individual Components.
   Rider users still need this installed.
4. **Git** — for the repo.

### Generating the plugin skeleton

```powershell
& "$env:LOCALAPPDATA\Playnite\Toolbox.exe" new GenericPlugin "Remote Play Duplicator" "C:\src\playnite_duplicate_addon\source"
```

Adjust the Toolbox path to your install. The template pins **PlayniteSDK 6.15.0** via
`packages.config`; bump it to 6.16.0.

Toolbox may produce a flatter layout than the plan's §12 tree. Keep whatever it generates if
it's simpler — don't fight the template.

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

The unit-testable surface is deliberately the pure logic: `BulkNameParser`, `CopyRules`, and
`GameCloneService`'s field mapping. Keep `BulkNameParser` and `CopyRules` in a project that
does **not** reference `PlayniteSDK`, so those tests stay portable.
`GameCloneServiceTests` necessarily binds to the SDK and is Windows-only.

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
& "$env:LOCALAPPDATA\Playnite\Toolbox.exe" pack "C:\src\playnite_duplicate_addon\source\RemotePlayDuplicator\bin\Release" "C:\src\playnite_duplicate_addon\dist"
```

Produces `RemotePlayDuplicator_x_y_z.pext`. Confirm the exact folder Toolbox expects after
generating — it wants the directory containing `extension.yaml` and the built assembly.

Release checklist:

- [ ] Build Release configuration
- [ ] Pack `.pext`
- [ ] Install into a clean Playnite profile
- [ ] Verify both context-menu commands
- [ ] Verify single duplicate and bulk workflows
- [ ] Restart Playnite, confirm entries persist
- [ ] Uninstall, confirm no broken Playnite state
- [ ] Update `CHANGELOG.md`
- [ ] Attach `.pext` to the GitHub release

## Authoring from macOS or Linux

You can write code anywhere; you can't build or run it without Windows. Options, best first:

1. **Windows VM or second machine.** Author wherever, push, pull on Windows, build and test
   there. Simplest and the only path that lets you actually run Playnite.
2. **Shared folder / network mount.** Faster loop than push-pull, but be careful with line
   endings and with `bin`/`obj` written by both sides.
3. **Cross-compile only.** There is a narrow path to *compiling* a net462 assembly on
   macOS/Linux: an SDK-style csproj with `<TargetFramework>net462</TargetFramework>`, a
   `PackageReference` to `Microsoft.NETFramework.ReferenceAssemblies`, `PlayniteSDK` from
   NuGet, and **zero XAML** — no `App.xaml`, no XAML settings view, any UI constructed in C#.
   That package ships reference assemblies for `PresentationCore`, `PresentationFramework`,
   `WindowsBase`, and `System.Xaml`, so referencing WPF types compiles fine.

   This is untested here, it diverges from the Toolbox template, and it still can't run
   Playnite. Only worth it if you want compile-level feedback while authoring.

Whichever you pick, write it down in the repo — it's the loop you'll run hundreds of times.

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
