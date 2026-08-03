# Playnite SDK notes

Verified against the [`JosefNemec/Playnite`](https://github.com/JosefNemec/Playnite) source,
the [API docs](https://api.playnite.link/docs/), and the NuGet feed on **2026-08-03**.

These are the findings that actually shape the design. Several contradict what you'd assume
from the public docs alone, and three of them will break a naive implementation.

## Versions

| | |
|---|---|
| Playnite stable | **10.56**, released 2026-05-26 |
| PlayniteSDK (NuGet) | **6.16.0**, published 2026-04-10 |
| SDK target framework | `.NETFramework4.6.2` **only** — no other TFMs, no dependencies |

The SDK lags the app: 10.56 shipped after 6.16.0. The Toolbox `GenericPlugin` template still
pins **6.15.0** via `packages.config`, so expect to bump it by hand after generating.

---

## The three that bite

### 1. `Game.GetCopy()` preserves `Id`

`Game.GetCopy()` exists (`Models/Game.cs`) and is the right starting point for a clone — but it
copies `Id = Id`. And `ItemCollection.Add` does:

```csharp
public virtual void Add(TItem itemToAdd)
{
    if (Items.ContainsKey(itemToAdd.Id))
        throw new Exception($"Item {itemToAdd.Id} already exists.");
```

So `Database.Games.Add(template.GetCopy())` **throws every time**. Assign
`clone.Id = Guid.NewGuid()` first — and do it *before* any `AddFile(..., clone.Id)` call, or
artwork lands in the template's folder (see #3).

`GetCopy()` also carries `GameId`, `PluginId`, `Playtime`, `PlayCount`, `LastActivity`,
`Added`, `Modified`. A clone inherits the template's play history and library-plugin ownership
unless you explicitly clear them. This is why the plan's copy rules are an allow-list rather
than a deny-list.

What it deep-copies: `GameActions`, `Links`, `Roms`, each via its own `GetCopy()`. So manual
re-cloning of `GameActions` is unnecessary — the "two games would share a mutable
`GameAction` instance" hazard doesn't exist.

What it shallow-copies: all the `*Ids` lists, via `.ToList()`. Fine — new list objects holding
immutable Guids.

What it doesn't copy at all (harmless — these are computed navigation properties resolved from
the `*Ids` lists): `Genres`, `Platforms`, `Developers`, `Publishers`, `Tags`, `Categories`,
`Features`, `Series`, `AgeRatings`, `Regions`, `Source`, `CompletionStatus`, `ReleaseYear`,
`IsCustomGame`, `InstallationStatus`, and the various `*Group` / `*Segment` fields.

Alternative if you ever need a true deep clone: `Playnite.SDK.Data.Serialization.GetClone<T>(T)`
(JSON round-trip). There is no `Game.GetClone()`. Don't confuse this with
`IItemCollection<T>.GetClone()`, which returns a copy of the *whole collection*.

**A `Game`'s collection properties default to `null`, not empty.** `GameActions`, `Links`,
`Roms`, `TagIds`, `GenreIds` and friends are all null on a freshly constructed `Game`, so any
code touching them needs a null guard. `GetCopy()` handles nulls fine and preserves them.
Verified by constructing a `Game` and reading the properties back.

Everything in this section was confirmed empirically, not just read from source: the SDK's
model types are plain POCOs and load on .NET 8, so you can probe them from a scratch console
app on any platform. That's also why the test project targets net8.0 — see
[`development.md`](development.md#testing).

### 2. `Add` returns `void`

`IItemCollection<TItem> : IItemCollection, ICollection<TItem>`, so `Add(Game)` inherits
`ICollection<T>.Add` and returns `void` — not the added game. `var created = Games.Add(clone);`
does not compile.

`void Add(IEnumerable<TItem> items)` also exists and is the right call for the bulk path.

The string-based overloads (`Add(string)`, `Add(List<string>)`, `Add(MetadataProperty)`)
**throw `NotSupportedException`** on the Games collection specifically. Only the `Game` and
`IEnumerable<Game>` overloads work.

`GamesCollection.Add` stamps `Added = Modified = DateTime.Now` itself, overwriting whatever you
set. Setting them yourself is harmless but pointless.

### 3. Sharing a media path between games is destructive

`Icon`, `CoverImage`, and `BackgroundImage` hold relative database paths of the form
`{parentGuid}\{filename}`, resolved against `{DatabasePath}\files\`. They are **scoped per game
Id**. (`BackgroundImage` may alternatively hold a raw HTTP URL, which is special-cased
throughout the codebase.)

Copying the template's path string onto a clone creates a cross-owned reference that Playnite's
lifecycle code does not expect. From `GamesCollection.cs`:

- **`Remove(Guid)`** calls `RemoveFile()` on `Icon`, `CoverImage`, and `BackgroundImage`.
  Deleting a clone **physically deletes the template's artwork**.
- **`Update(Game)`** calls `RemoveFile()` on the *old* path whenever the image changes.
  Re-covering one clone **destroys the file every other entry still points at**.

The only safe way to reuse artwork is to give each clone its own physical copy:

```csharp
// clone.Id must already be the NEW Guid
static string CopyMedia(IGameDatabaseAPI db, string dbPath, Guid newParentId)
{
    if (dbPath.IsNullOrEmpty()) return null;
    if (dbPath.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return dbPath;
    return db.AddFile(db.GetFullFilePath(dbPath), newParentId);
}
```

Confirmed on `IGameDatabaseAPI`:

```csharp
string AddFile(string path, Guid parentId);
string GetFullFilePath(string databasePath);
string GetFileStoragePath(Guid parentId);   // creates the directory
void SaveFile(string id, string path);
void RemoveFile(string id);
```

Two guards matter. `AddFile` throws `FileNotFoundException` for a path that doesn't exist, so
it rejects URLs — hence the short-circuit. And `GetFullFilePath` is a naive `Path.Combine`
that produces garbage for an HTTP `BackgroundImage`.

`AddFile` copies to a fresh `{Guid}{ext}` filename with no image re-encoding, and creates the
target directory implicitly. It has a re-use short-circuit when source and target directories
match — which is the second reason #1 must be fixed first.

---

## Menus

```csharp
public virtual IEnumerable<GameMenuItem> GetGameMenuItems(GetGameMenuItemsArgs args)
```

`GameMenuItem : PluginMenuItem` — `Icon` (string), `Description` (string), `MenuSection`
(string), and `Action` as `Action<GameMenuItemActionArgs>`.

`GetGameMenuItemsArgs` exposes `List<Game> Games` plus `bool IsGlobalSearchRequest`.
`GameMenuItemActionArgs` exposes `List<Game> Games` and `GameMenuItem SourceItem`.

**Nesting uses `|`.** `MenuHelpers.GenerateMenuParents` splits `MenuSection` on `|`, so
`"Duplicate Entry|Advanced"` produces a two-level submenu. `""` or `null` puts the item
at the context-menu root.

**A leading `@` is main-menu-only.** `MainMenu.cs` special-cases `MenuSection == "@"` and
`StartsWith("@")` to nest under Extensions. `GameMenu.cs` does no such handling — it passes
`MenuSection` straight to `GenerateMenuParents`, so a leading `@` on a `GameMenuItem` renders
as a **literal `@` character** in the visible menu label.

Menu items are constructed every time the menu opens, so `GetGameMenuItems` must stay cheap —
inspect the selection and return. All real work goes in the `Action`.

## Building UI in code

Two things bite when you construct controls rather than declaring them in XAML.

**A code-created `TextBlock` does not get the theme's text colour.** Playnite styles specific
control types; a bare `TextBlock` falls back to the WPF default, which is near-black and
invisible on a dark theme. Bind it to the theme's own brush:

```csharp
block.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
```

Desktop themes define `TextBrush`, `GlyphBrush`, `NormalBrush`, `ControlBackgroundBrush`,
`PopupBackgroundBrush`, `HoverBrush` and friends (`Themes/Desktop/Default/Constants.xaml`).
The same applies to a `CheckBox`'s string content — pass a themed `TextBlock` instead.

**Never set `SizeToContent` or `ResizeMode` on a window from `Dialogs.CreateWindow`.** That
window carries Playnite's custom chrome as a control template. `SizeToContent` measures the
template rather than your content, so the window lays out wrong or comes up blank, and
`ResizeMode` fights the same chrome. Give it an explicit `Width` and `Height` and wrap the
content in a `ScrollViewer` — that combination is what the dialogs that render correctly use.

**`ShowMessage` with a custom `MessageBoxOption` list only fits about three buttons.**
`MessageBoxWindow` appends every option to a single-row `StackPanel` and sizes the window to
the *message text*, not the buttons. Four options pushed the last two outside the window
entirely — invisible, unreachable — and the window rendered with an unthemed white background
and white-on-white text. Two options render correctly.

**`SelectString` renders unthemed on some setups** — white background, white text, unreadable.
Reported repeatedly against Playnite's own input window, and not fixable from outside it. If
your extension needs text input, build the window yourself; the recipe below is what works.

**What does render reliably:** a window from `Dialogs.CreateWindow` with an explicit `Width`
and `Height`, chrome untouched, text bound to `TextBrush`. And `ShowMessage` with at most two
options. Anything beyond that has bitten this project at least once.

For anything beyond a couple of choices, build a window with `Dialogs.CreateWindow` and lay the
options out yourself. That also lets each option carry its own explanation instead of cramming
them all into the message.

## Dialogs

```csharp
StringSelectionDialogResult SelectString(string messageBoxText, string caption, string defaultInput);
StringSelectionDialogResult SelectString(string messageBoxText, string caption, string defaultInput, List<MessageBoxToggle> options);
void ShowSelectableString(string messageBoxText, string caption, string defaultInput);
Window CreateWindow(WindowCreationOptions options);
GlobalProgressResult ActivateGlobalProgress(Action<GlobalProgressActionArgs> action, GlobalProgressOptions options);
GlobalProgressResult ActivateGlobalProgress(Func<GlobalProgressActionArgs, Task> action, GlobalProgressOptions options);
MessageBoxResult ShowMessage(string text);
MessageBoxResult ShowMessage(string text, string caption);
MessageBoxResult ShowMessage(string text, string caption, MessageBoxButton button);
MessageBoxResult ShowMessage(string text, string caption, MessageBoxButton button, MessageBoxImage icon);
MessageBoxOption ShowMessage(string text, string caption, MessageBoxImage icon, List<MessageBoxOption> options);
MessageBoxResult ShowErrorMessage(string text);
MessageBoxResult ShowErrorMessage(string text, string caption);
```

- `StringSelectionDialogResult { bool Result; string SelectedString; }`
- `GlobalProgressResult { Exception Error; bool? Result; bool Canceled; }` — all get-only
- `GlobalProgressOptions(string text)` with `Text`, `Cancelable`, `IsIndeterminate` (default `true`)
- `GlobalProgressActionArgs` gives `CancelToken`, `MainContext`, `MainDispatcher`,
  `ProgressMaxValue`, `CurrentProgressValue`, `Text`
- `WindowCreationOptions { ShowMinimizeButton, ShowMaximizeButton, ShowCloseButton }` — all default `true`

`SelectString` is single-line, so it can't take a pasted list — the bulk dialog needs
`CreateWindow`. The `List<MessageBoxToggle>` overload is a good fit for the single-duplicate
copy-rule checkboxes, though.

`ShowErrorMessage` has no icon or button overloads.

## Main view

```csharp
void SelectGame(Guid gameId);
void SelectGames(IEnumerable<Guid> gameIds);
IEnumerable<Game> SelectedGames { get; }
List<Game> FilteredGames { get; }
void SwitchToLibraryView();
void OpenEditDialog(Guid gameId);
void OpenEditDialog(List<Guid> gameIds);
```

`SelectGames` + `SwitchToLibraryView` is how the add-on hands created entries to the user for
metadata download.

## Metadata download

There is no single call equivalent to `Library > Download metadata...` — grepping
`IPlayniteAPI`, `IGameDatabase`, `IMainViewAPI` and `Plugin` for `DownloadMetadata` /
`MetadataDownload` returns nothing.

**But the pieces that dialog is built on are fully public**, so a plugin can drive the user's
own metadata extensions directly:

```csharp
foreach (var plugin in PlayniteApi.Addons.Plugins.OfType<MetadataPlugin>())
{
    using (var provider = plugin.GetMetadataProvider(new MetadataRequestOptions(game, true)))
    {
        if (provider.AvailableFields.Contains(MetadataField.CoverImage))
        {
            MetadataFile cover = provider.GetCoverImage(new GetMetadataFieldArgs());
        }
    }
}
```

- `IAddons.Plugins` → `List<Plugin>`; filter for `MetadataPlugin`
- `MetadataPlugin` — `Name`, `SupportedFields`, `GetMetadataProvider(MetadataRequestOptions)`
- `MetadataRequestOptions(Game gameData, bool backgroundDownload)` — pass `true` so providers
  don't pop their own selection UI
- `OnDemandMetadataProvider : IDisposable` — `AvailableFields` plus `GetName`, `GetDescription`,
  `GetCoverImage`, `GetBackgroundImage`, `GetIcon`, `GetGenres`, `GetDevelopers`,
  `GetPublishers`, `GetFeatures`, `GetTags`, `GetAgeRatings`, `GetSeries`, `GetRegions`,
  `GetPlatforms`, `GetReleaseDate`, `GetCriticScore`, `GetCommunityScore`, `GetLinks`,
  `GetInstallSize`
- `MetadataField` enum: `Name=0, Genres=1, ReleaseDate=2, Developers=3, Publishers=4, Tags=5,
  Description=6, Links=7, CriticScore=8, CommunityScore=9, Icon=10, CoverImage=11,
  BackgroundImage=12, Features=13, AgeRating=14, Series=15, Region=16, Platform=17,
  InstallSize=18`
- `MetadataFile` — `Path` (local path *or* URL), `Content` (bytes), `FileName`, `HasContent`

### Never mutate the `Game` the database hands you

`Database.Games.Get(id)` returns **the live instance Playnite's UI is data-bound to**. `Game`
raises `PropertyChanged`, so setting a property on it from a background thread — which is where
`ActivateGlobalProgress` runs your action — fires change notifications across threads into a
bound `ListCollectionView`. The view's internal index goes stale, and Playnite then dies on the
next mouse click in the library with:

```
System.ArgumentOutOfRangeException: Index was out of range
   at System.Windows.Data.ListCollectionView.InternalItemAt(Int32 index)
   at System.Windows.Controls.ListBox.MakeAnchorSelection(...)
   at System.Windows.Controls.ListBoxItem.OnMouseLeftButtonDown(...)
```

The crash carries no frames from your assembly and can land tens of seconds after your code
finished, which makes it easy to misattribute.

Always write to a copy:

```csharp
var update = api.Database.Games.Get(id).GetCopy();
update.CoverImage = newPath;
api.Database.Games.Update(update);
```

Playnite's own `MetadataDownloader` does exactly this, with the comment *"We need to get new
instance from DB in case game got edited or deleted"* (`MetadataDownloader.cs`). `Update()`
marshals properly; direct property writes do not.

### Never use interactive mode from a plugin

`MetadataRequestOptions(game, backgroundDownload)` takes a flag, and `false` sounds
attractive — it makes the provider show its own match picker, which would let a user resolve
an ambiguous title like "Avatar". **Don't.** Driving it from a plugin froze Playnite to a
black screen and killed the app.

Playnite's own bulk downloader passes **`true` on every single call** — `MetadataDownloader.cs`
contains exactly one `MetadataRequestOptions` construction and zero uses of `false`. The
interactive path exists for one specific place in Playnite's own UI and isn't built to be
driven from outside it.

With `true`, `IgdbLazyMetadataProvider` matches on name, release year and library ids, and on
no match sets an empty result so every field is skipped silently. That's the supported
behaviour. To help a user disambiguate, change what you *search for* rather than how you
search: build a proxy `Game` carrying the corrected title and pass that in the request. The
provider only reads `Name`, release year and library ids off it, so results still apply to the
real game, and a misbehaving provider can't mutate the actual record.

### Two more gotchas

- **`GetMetadataFieldArgs.CancelToken` is read-only.** There's a parameterless constructor and
  no way to inject your own token, so cancellation has to be honoured by your own loop.
- **There is no HTTP downloader in the SDK.** A `MetadataFile` may carry only a URL, so you
  need your own fetch — and on .NET Framework 4.6.2 that means setting
  `ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12` first, or image CDNs
  will refuse the connection.

Converting provider output into library objects is also supported directly:
`IItemCollection<T>.Add(IEnumerable<MetadataProperty>)` returns the resolved items, matching
existing entries by name and creating only what's missing. `MetadataProperty` has three
concrete forms — `MetadataNameProperty`, `MetadataIdProperty`, `MetadataSpecProperty`.

`IMainViewAPI.SelectGames` + `SwitchToLibraryView` remain useful for handing results back to
the user, but they're no longer the only option.

## `GameAction`

`GetCopy()` exists and carries all 15 fields:

`Path`, `Arguments`, `AdditionalArguments`, `OverrideDefaultArgs`, `WorkingDir`, `Type`,
`TrackingMode`, `TrackingPath`, `IsPlayAction`, `Name`, `InitialTrackingDelay` (int, default 0),
`TrackingFrequency` (int, default 2000), `EmulatorId` (Guid), `EmulatorProfileId` (string),
`Script`.

```csharp
enum GameActionType  { File = 0, URL = 1, Emulator = 2, Script = 3 }
enum TrackingMode    { Default = 0, Process = 1, Directory = 2, OriginalProcess = 3, ProcessName = 4 }
```

Because `GetCopy()` covers everything, the clone service should call it rather than enumerate
fields — an enumeration silently drops whatever gets added in a future SDK version.

## `Game` fields confirmed present in SDK 6.x

`IncludeLibraryPluginAction`, `OverrideInstallState`, `SortingName`, `Roms`
(`ObservableCollection<GameRom>`), `CompletionStatusId`, `PreScript`, `PostScript`,
`GameStartedScript`, `UseGlobalPreScript`, `UseGlobalPostScript`,
`UseGlobalGameStartedScript`, `Manual`, `EnableSystemHdr`, `InstallSize`, `LastSizeScanDate`,
`GameActions` (`ObservableCollection<GameAction>` — note: renamed from the pre-6.x
`OtherActions`).

**Making a clone manual-safe:** `Game.IsCustomGame` is derived from `PluginId == Guid.Empty`.
So detaching a clone from the library plugin that owned its template is:

```csharp
clone.PluginId = Guid.Empty;
clone.GameId = null;
```

Without this, a Steam/GOG/Xbox library sync can overwrite or delete the clone.

## Extension manifest

Required: `Id`, `Name`, `Author`, `Version`, `Module`, `Type`. Optional: `Icon`, `Links`.

`Version` must parse as a .NET `System.Version` or `VerifyManifest()` throws.
`Type` ∈ `{ Script, GenericPlugin, GameLibrary, MetadataProvider }`.

The Toolbox template uses `Id: <Name>_<guid>`.

**The manifest `Id` and the plugin class's `public override Guid Id` are unrelated.** Toolbox
generates one Guid and substitutes it into both files, so they match by construction — but
`ExtensionFactory` never compares them. It only checks `plugin.Id != default` and that it isn't
already loaded, then keys the plugin registry by the class Guid. The manifest `Id` is a
*string* used for addon identity and updates. Matching them is convention, not enforcement.

## Build constraints

**Toolbox.exe is Windows-only** — a legacy non-SDK `v4.6.2` exe that depends on Playnite core
(WPF, registry, `PlaynitePaths`). Playnite itself is Windows-only; Linux support is a stated
intention, not shipped.

The generated `GenericPlugin` template can't build on macOS or Linux: it's a legacy
`ToolsVersion="15.0"` csproj with `packages.config`, `App.xaml`, and a XAML settings view. XAML
markup compilation for .NET Framework WPF needs `PresentationBuildTasks` /
`Microsoft.WinFX.targets`, which ship only with the Windows targeting pack.

**This project therefore doesn't use the Toolbox template.** It's an SDK-style csproj targeting
`net462` with `PackageReference Microsoft.NETFramework.ReferenceAssemblies` and **zero XAML** —
that package ships reference assemblies for `PresentationCore`, `PresentationFramework`,
`WindowsBase` and `System.Xaml`, so referencing WPF types compiles fine anywhere. Confirmed
working: `dotnet build -c Release` produces a loadable net462 assembly on macOS ARM.

You still can't *run* Playnite without Windows, and `Toolbox.exe pack` is still Windows-only.
See [`development.md`](development.md).

Playnite's docs recommend Visual Studio or Rider and explicitly warn off VS Code, whose C#
tooling only handles .NET 5+.

## Sources

- [Playnite releases](https://github.com/JosefNemec/Playnite/releases)
- [PlayniteSDK on NuGet](https://www.nuget.org/packages/PlayniteSDK)
- [Game class](https://api.playnite.link/docs/api/Playnite.SDK.Models.Game.html)
- [GameAction class](https://api.playnite.link/docs/api/Playnite.SDK.Models.GameAction.html)
- [IDialogsFactory](https://api.playnite.link/docs/api/Playnite.SDK.IDialogsFactory.html)
- [Extension manifest](https://api.playnite.link/docs/tutorials/extensions/extensionsManifest.html)
- [Custom menus](https://api.playnite.link/docs/tutorials/extensions/menus.html)
- [C# plugins](https://api.playnite.link/docs/tutorials/extensions/plugins.html)
- [Working with the game library](https://api.playnite.link/docs/tutorials/extensions/library.html)
- [Data directories](https://api.playnite.link/docs/tutorials/extensions/dataDirectory.html)
- [Toolbox](https://api.playnite.link/docs/tutorials/toolbox.html)
- [Playnite 11 dev notes](https://api.playnite.link/docs/wpfdevel11/manual/plugins.html)
