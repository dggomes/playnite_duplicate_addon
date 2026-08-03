# Contributing

Thanks for taking a look. This is a small, focused add-on — the goal is that it does one thing
reliably rather than many things.

## Before you start

Read [`docs/implementation-plan.md`](docs/implementation-plan.md) for scope and design, and
[`docs/sdk-notes.md`](docs/sdk-notes.md) for the Playnite SDK behaviours that constrain the
implementation. Several of those are non-obvious and contradict what the public docs imply.

For anything larger than a bug fix, open an issue first so we can agree on the approach.

## Setup

You need Windows. Playnite, Toolbox.exe, and .NET Framework WPF XAML compilation are all
Windows-only. [`docs/development.md`](docs/development.md) has the full setup and dev loop.

## Testing your change

The unit-testable surface is the pure logic — `BulkNameParser`, `CopyRules`, and
`GameCloneService`'s field mapping. Add tests there.

Everything else is manual, in a real Playnite profile. **Back up your profile first**
(`Settings > Backup`) or work in a separate portable install. The §15 test matrix in the
implementation plan is the checklist.

Two checks are mandatory for any change touching the clone path:

**Media safety.** Duplicate a game with *reuse template media*, delete the clone, and confirm
the template still has its cover. Then re-cover the clone and check again. Playnite physically
deletes media files on remove and on update, so a shared media path silently destroys the
user's artwork. Each clone must own its files — check that `%AppData%\Playnite\library\files\`
has separate Guid folders.

**Identity safety.** Clone a Steam/GOG/Xbox-imported game, run a library update, and confirm
the clone survives and isn't claimed by that integration.

Say in your PR which checks you actually ran. "Didn't test X" is useful information; a silent
gap isn't.

## Pull requests

- One logical change per PR
- Match the surrounding code style
- Update `CHANGELOG.md` under `[Unreleased]`
- **Call out any change to default copy rules explicitly** — those change what users' libraries
  end up looking like, without them asking

## Reporting bugs

Include your Playnite version, the add-on version, what you did, what happened, and what you
expected. Relevant lines from `%AppData%\Playnite\playnite.log` are usually decisive —
extension load failures and unhandled exceptions from menu actions both land there.

For a clone that doesn't launch, include the template's and the clone's `Path`, `Arguments`,
and `WorkingDir` from the game edit dialog.

## License

Contributions are licensed under the [MIT License](LICENSE).
