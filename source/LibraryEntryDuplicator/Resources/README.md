# Badge artwork

These are the default service badges composited onto game covers:

| File | Service |
|---|---|
| `XB_RemotePlay.png` | Xbox |
| `PS_RemotePlay.png` | PlayStation |
| `GFN_RemotePlay.png` | GeForce NOW |
| `LUNA_RemotePlay.png` | Amazon Luna |

All are 261×282 PNGs with an alpha channel, sized for the reference 810×1080 cover canvas.

## Third-party trademarks

These images incorporate **trademarks and logos owned by Microsoft, Sony Interactive
Entertainment, NVIDIA and Amazon** respectively. They were not created by this project and are
**not covered by its MIT licence**. This project is not affiliated with, endorsed by, or
connected to any of those companies.

See [`NOTICE.md`](../../../NOTICE.md) in the repository root before redistributing or forking.

## Using your own artwork

Nothing in the badging pipeline depends on these specific files. In the add-on's settings, set
`Xbox badge path` / `PlayStation badge path` to any PNG you like; those overrides take
precedence over the shipped files.

Requirements for a drop-in replacement:

- **261×282 pixels** with transparency, to sit correctly at (518, 768) on an 810×1080 cover
- A different size still works under the *proportional* fit policy, which scales by cover
  width — but under the default *strict* policy the geometry assumes the reference dimensions

Adding a service means editing one file: add the enum member to `RemotePlayPlatform`, then add
it to `RemotePlayPlatforms.All`, `DisplayName` and `BadgeFileName`. Every dialog, the settings
override list and the tests all read from those, so nothing else needs touching.
