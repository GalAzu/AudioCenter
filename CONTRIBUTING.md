# Contributing

Bug reports, test results from other machines, sound design opinions and code are all welcome. You don't need to be a programmer to help.

## The most useful things right now

- Run the REAPER bridge on Windows, or with your own sessions and plug-ins, and report what happens.
- Try Audio Center on Windows, a phone, or Unity 6000.0.
- Tell us where the windows or the guide confused you.

## Open the project

1. Fork the repository on GitHub, then clone your fork.
2. Open the `DevProject` folder in Unity 6000.6 or newer. It uses the package straight from the `AudioCenter` folder, so your edits apply at once.
3. Choose **Tools > Audio Center > Setup** and build a demo. `DevProject/Assets` isn't stored in Git, so it starts empty.

## Install from your fork

```
https://github.com/YOUR-NAME/AudioCenter.git?path=/AudioCenter#your-branch
```

If you change the REAPER scripts, also change the addresses in `index.xml` to your fork. ReaPack downloads from there.

## Run the tests

In Unity, open **Window > General > Test Runner**. Run both **EditMode** and **PlayMode**.

## Where things are

| Folder | What it holds |
|---|---|
| `AudioCenter/Runtime` | What ships in the game |
| `AudioCenter/Runtime/Logic` | Rules with no scene objects, such as limits and the music clock. The easiest part to test |
| `AudioCenter/Editor` | Windows, setup, checks and the Unity side of REAPER |
| `AudioCenter/Reaper~` | The REAPER scripts, in Lua |
| `AudioCenter/Demo` | The demo scenes' scripts |
| `AudioCenter/Tests` | Tests |

## Before you open a pull request

- Keep it to one change, and say what it's for.
- Use plain Unity audio. No paid packages and no middleware.
- Playing a sound must not create garbage while the game runs.
- Pass references in fields. Don't search the scene for objects.
- Write window text for audio people: short, and without programming words.
- Add a test for a rule or a bug fix, and a line to `AudioCenter/CHANGELOG.md`.
- Only add audio or images you made or have the right to share.

Your contribution is shared under the [MIT licence](LICENSE).
