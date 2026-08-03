# Notices and attributions

## No affiliation

**Library Entry Duplicator is an independent, unofficial, community project.**

It is not affiliated with, authorised by, endorsed by, sponsored by, or in any way officially
connected to any of the following, nor to any of their subsidiaries or affiliates:

- **Playnite** and Josef Nemec
- **Microsoft Corporation** — Xbox, Xbox Cloud Gaming, Xbox Remote Play, Microsoft Edge, Windows
- **Sony Interactive Entertainment** — PlayStation, PS Remote Play
- **NVIDIA Corporation** — GeForce NOW
- **Amazon.com, Inc.** — Amazon Luna
- **Valve Corporation** — Steam, Steam Link
- **GOG sp. z o.o.**, **Amazon**, **Epic Games**, or any other storefront or platform
- **Better xCloud** and its authors
- **Moonlight** / **Sunshine** and their contributors
- **IGDB**, **Twitch**, or any metadata provider

No endorsement by any of these parties is claimed or implied.

## Trademarks

All product names, logos, brands, trademarks and registered trademarks are the property of
their respective owners. All company, product and service names used in this project are for
identification purposes only.

Where such names appear — in documentation, in the user interface, in preset names, or in
example configuration — they are used **nominatively**: solely to describe what this software
interoperates with, so that users can find and understand the relevant functionality. Such use
does not imply affiliation, sponsorship or endorsement.

## Bundled artwork

> **Read this before redistributing this project or publishing a fork.**

`source/LibraryEntryDuplicator/Resources/` contains badge images used to mark cloud-gaming
entries in a Playnite library:

| File | Depicts | Rights holder |
|---|---|---|
| `XB_RemotePlay.png` | Xbox branding and logo | Microsoft Corporation |
| `PS_RemotePlay.png` | PlayStation branding and logo | Sony Interactive Entertainment |
| `GFN_RemotePlay.png` | GeForce NOW branding and logo | NVIDIA Corporation |
| `LUNA_RemotePlay.png` | Amazon Luna branding and logo | Amazon.com, Inc. |

These images incorporate **third-party trademarks and copyrighted logos owned by the
respective companies above**. They were not created by this
project's authors, and **they are not covered by this project's MIT licence**. The MIT licence
in [`LICENSE`](LICENSE) applies to the **source code of this project only**.

No claim of ownership is made over these images. They are included for the convenience of
end users personalising their own private game libraries. If you are a rights holder and want
them removed, please open an issue and they will be taken out promptly.

**You can avoid the bundled artwork entirely.** The add-on accepts your own badge images —
point `Xbox badge path` and `PlayStation badge path` in the add-on settings at any 261×282
PNG with transparency. Nothing in the badging pipeline depends on the shipped files.

## Third-party software

| Component | Licence | Used how |
|---|---|---|
| [Playnite SDK](https://github.com/JosefNemec/Playnite) | MIT | Referenced at build time; provided by the Playnite host at runtime. Not redistributed — see the `ExcludeAssets="runtime"` note in the csproj. |
| [xUnit.net](https://xunit.net) | Apache-2.0 | Test-only dependency, not shipped |
| [Microsoft.NETFramework.ReferenceAssemblies](https://github.com/microsoft/dotnet) | MIT | Build-time only, not shipped |

The distributed `.pext` contains only this project's own compiled assembly, its manifest, its
icon, and the badge images described above.

## This project's own licence

Source code is [MIT licensed](LICENSE) © 2026 Daniel Gomes. That covers the code and
documentation authored here — not the third-party trademarks, logos or artwork referenced
above.
