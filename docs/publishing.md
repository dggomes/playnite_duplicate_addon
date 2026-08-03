# Publishing to Playnite's add-on database

Getting listed in Playnite's in-app `Add-ons > Browse` browser is a pull request to
[`JosefNemec/PlayniteAddonDatabase`](https://github.com/JosefNemec/PlayniteAddonDatabase).
Issues are disabled there; a PR is the only route.

## Two manifests, only one of them submitted

| File | Lives in | Purpose |
|---|---|---|
| [`Manifest/dggomes_LibraryEntryDuplicator.yaml`](../Manifest/dggomes_LibraryEntryDuplicator.yaml) | **this repo** | Which versions exist, and where to download them |
| [`Manifest/addon-database-entry.yaml`](../Manifest/addon-database-entry.yaml) | copied into the **database repo** | How the listing looks: name, description, icon, tags |

The database entry points at the raw URL of the installer manifest. Playnite's service
dereferences it — the client never fetches your URL directly.

**The `AddonId` must be identical in both, and identical to `extension.yaml`'s `Id`.** Three
separate code paths compare them: Toolbox rejects a mismatch outright, update checks look the
add-on up by the installed extension's Id, and the browser decides whether to show "Installed"
the same way. A mismatch fails silently in the last two.

## First listing

1. Build and package a release — see [`development.md`](development.md#packaging) — and attach
   the `.pext` to a GitHub release.
2. Make sure `Manifest/dggomes_LibraryEntryDuplicator.yaml` has a package entry pointing at
   that release asset.
3. Validate both files. Toolbox ships with every Playnite install:

   ```powershell
   & "$env:LOCALAPPDATA\Playnite\Toolbox.exe" verify installer https://raw.githubusercontent.com/dggomes/playnite-library-entry-duplicator/main/Manifest/dggomes_LibraryEntryDuplicator.yaml
   & "$env:LOCALAPPDATA\Playnite\Toolbox.exe" verify addon .\Manifest\addon-database-entry.yaml
   ```

   Invalid manifests are the single most common rejection reason, and the check is cheap.

4. Fork the database repo, copy `addon-database-entry.yaml` to
   `addons/generic/dggomes_LibraryEntryDuplicator.yaml`, open a PR.

Merges are typically same-day. Once merged the add-on appears within about a minute, and gets
a deep link: `playnite://playnite/installaddon/LibraryEntryDuplicator_c8f78bcb-0f69-41fb-813b-e553a71f21f7`

## Every release after that

**No database PR.** Prepend a new entry to `Manifest/dggomes_LibraryEntryDuplicator.yaml` and
push to `main`. Playnite's service re-reads it.

Keep every historical package in the list — Playnite builds a user's update changelog by
concatenating every entry between their installed version and the target, so deleting old ones
truncates what they see.

Only re-submit to the database to change listing metadata: name, description, tags, icon,
screenshots, links.

## `RequiredApiVersion` is the one to get right

This is the SDK version the assembly was compiled against, and Playnite's compatibility check
is stricter than it looks:

```csharp
a.RequiredApiVersion.Major == apiVersion.Major && a.RequiredApiVersion <= apiVersion
```

Major must match **exactly**, and the rest must be less than or equal to the user's SDK.

**Too high and the package is invisible** — no error, no message, the browser simply offers
nothing to install. Playnite users lag well behind the newest release, so building against the
latest SDK for no reason locks out a large share of them.

So the csproj pins the **lowest** SDK that carries every API this add-on actually calls, which
is **6.13.0** — `IMainViewAPI.OpenEditDialog`, used by `Pick each match`, landed there. Verified
by compiling against each version in turn: 6.12 and below fail on that one call.

If you add an API from a newer SDK, raise the pin to the lowest version that has it, and check
what it costs in reach before doing so.

## Content rules

The only rule the maintainer has ever articulated is **no piracy facilitation**. There is no
CONTRIBUTING file, no code of conduct, and no automated gate — Josef Nemec reviews personally.

**On the bundled badge artwork:** the database has no policy on trademarked assets, and
Playnite's own first-party extensions bundle store logos (Xbox, Steam, GOG, Epic, Amazon), so
this isn't a listing blocker. The residual risk is upstream of Playnite — a rights-holder
complaint against this repo — not the submission. See [`NOTICE.md`](../NOTICE.md); the badge
paths are user-overridable in settings, so anyone redistributing can swap them out.
