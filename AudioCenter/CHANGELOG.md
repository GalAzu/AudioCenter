# Changelog

## [0.4.0] - 2026-12-17

Unity:

- Layers: a sound can play several sets of clips together, each with its own variation, level, pitch, delay and chance.
- Randomness: pan, start point, filter, chance, delay, and how rare large changes are. Presets, copy and paste.
- Bursts, slow movement for loops, and duller sound at a distance.
- Choose how many recent clips may not repeat. Play ten in a row to hear the range.
- Sound Switch picks between sounds by name. Random Ambience takes several sounds and has limits and an area.
- Game values can fall at another speed than they rise.

REAPER. Every action has now been run in REAPER 7.86 on a Mac, with real deliveries to Unity:

- Tracks named `@swing` or `@tail` become layers of a sound, as they already did for music.
- Rename regions: find and replace, and add text. Numbers and layers stay in place.
- The panel has a Check button, and its tools work on the rows you picked.
- A region with no sound in it is not sent, so it can't replace good audio in Unity.
- The bridge only holds what gets sound into Unity. Make variations of selected items was removed, and connecting again removes it from REAPER too.
- A step-by-step guide from an empty session to sounds in Unity.
- Import stems as music: stems exported from Cubase or another DAW become one piece, with a track for each layer, a region that ends on a bar, the tempo, the intro and exit cues. Importing again replaces the audio and keeps the markers.

Fixed:

- A loop that lost its voice in a busy moment never came back. It now waits, and fades back in. `SoundHandle.IsWaiting` and the Live tab show it.
- Sending from REAPER while the game played in the Editor silenced the loops and music that used the file.
- A second send could start while the first was running.
- An error during a send could leave REAPER's render settings changed.
- Regions with plug-ins that change their own settings showed as changed forever.
- Sounds were sent silent when another app was in front of REAPER, for example after switching to Unity during a send.
- Every region showed as changed after a session was closed and opened again.
- Set up tracks no longer adds an empty example region. It was sent to Unity as silent music.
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
