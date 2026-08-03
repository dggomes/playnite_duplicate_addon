# Badge artwork

`XB_RemotePlay.png` and `PS_RemotePlay.png` are the default Remote Play badges composited onto
game covers. Both are 261×282 PNGs with an alpha channel, sized for the reference 810×1080
cover canvas.

## Third-party trademarks

These images incorporate **trademarks and logos owned by Microsoft Corporation and Sony
Interactive Entertainment** respectively. They were not created by this project and are **not
covered by its MIT licence**. This project is not affiliated with, endorsed by, or connected to
either company.

See [`NOTICE.md`](../../../NOTICE.md) in the repository root before redistributing or forking.

## Using your own artwork

Nothing in the badging pipeline depends on these specific files. In the add-on's settings, set
`Xbox badge path` / `PlayStation badge path` to any PNG you like; those overrides take
precedence over the shipped files.

Requirements for a drop-in replacement:

- **261×282 pixels** with transparency, to sit correctly at (518, 768) on an 810×1080 cover
- A different size still works under the *proportional* fit policy, which scales by cover
  width — but under the default *strict* policy the geometry assumes the reference dimensions

Adding a platform means extending `RemotePlayPlatform` and
`BadgeAssetProvider.FileNameFor`.
