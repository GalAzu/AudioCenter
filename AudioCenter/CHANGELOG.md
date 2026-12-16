# Changelog

## [Unreleased]

- The Editor's Pause button no longer drops playing sounds. Loops used to restart from the beginning when you resumed.
- The Live tab's meters stay readable when the window is docked in a narrow column.

## [0.3.0] - 2026-12-16

- The package is now called Audio Center. Nothing else changed.
- If you installed 0.2.0 under the name Roomtone: remove it, then install from the new address. In code, change `using Roomtone` to `using AudioCenter`. Rename the folder `Assets/Roomtone` to `Assets/AudioCenter`, and the settings file in its `Resources` folder to `AudioCenterSettings`.

## [0.2.0] - 2026-12-16

- The package is now called Roomtone.
- REAPER bridge: send regions as sounds, variations, layered music, intros and exit cues, replace them in place, and go back to the session from Unity. Written from REAPER's documentation and not yet run inside REAPER.
- REAPER tools: dockable panel, regions from items, variations, numbering, checks, track setup.
- Music can leave a track at chosen exit cues, with the Next Cue setting.
- Check tab: loudness of every sound, and one click to even out variations.

## [0.1.0]

First version: sound events, buses, ducking, mix states, layered music, dialogue, surfaces, ambience, zones, occlusion, banks, captions, the Roomtone window, the setup window, project checks, and 2D and 3D demos.
