# Audio Center

**Game audio for Unity 6 that a sound designer can run without waiting for a programmer.** Visual editors, layered music and live profiling inside Unity, and a two-way bridge to REAPER. It uses Unity's own audio only: no middleware and nothing to buy. 2D and 3D. MIT licence.

[Get started](AudioCenter/Documentation~/Getting-started.md) · [Manual](AudioCenter/Documentation~/Manual.md) · [REAPER](AudioCenter/Documentation~/Reaper.md) · [Contribute](CONTRIBUTING.md) · [Changes](AudioCenter/CHANGELOG.md)

![Unity with the 3D demo playing and Audio Center docked beside it, showing every sound live](AudioCenter/Documentation~/images/editor.png)

## Install

You need Unity 6000.0 or newer, and [Git](https://git-scm.com) on your computer.

1. In Unity, open **Window > Package Management > Package Manager**.
2. Press **+** and choose **Install package from git URL**.
3. Paste this and press **Install**:

```
https://github.com/GalAzu/AudioCenter.git?path=/AudioCenter
```

The setup window opens by itself. It makes your mixer, brings in your audio and can build a playable demo. The [illustrated guide](AudioCenter/Documentation~/Getting-started.md) shows each step.

To stay on one version, add its tag from the [releases page](https://github.com/GalAzu/AudioCenter/releases) to the end of the address, for example `?path=/AudioCenter#v0.4.0`.

## From REAPER to the game

Name a region, press **Send**, and it is a sound in Unity. There is no export, no import and no dragging files.

![A REAPER session with named regions for footsteps, a door, a click, ambience and music](AudioCenter/Documentation~/images/reaper-session.png)

- `step_grass_01` to `step_grass_04` arrive as **one sound with four variations**, at the right level, on the right bus.
- `mus_battle` arrives as **music** with its tempo, intro, layers and exit cues.
- Tracks named `@swing` and `@metal` arrive as **layers** of one sound.
- The panel shows what is new, what changed and what Unity already has. Send again, and the same clips are replaced.
- **Edit in REAPER** takes you from a sound in Unity back to its region.

![The Audio Center panel in REAPER](AudioCenter/Documentation~/images/reaper-panel.png)

It works on plain REAPER. [Set it up and send your first sounds](AudioCenter/Documentation~/Reaper.md)

## What you can do

| | |
|---|---|
| **Sounds** | Variations, layers, bursts, random volume, pitch, pan, start and filter, slow movement, limits, cooldowns, distance curves, walls that muffle |
| **Music** | Layers that follow intensity, intros, changes on the beat or bar, exit cues, stingers |
| **Mix** | Buses, ducking, mix states such as Underwater, volume sliders that save |
| **World** | Emitters, zones, random ambience, footsteps that follow the ground |
| **Speech** | A dialogue queue with captions |
| **Find problems** | See what played and what was refused, and why. Check memory, import settings and loudness |
| **REAPER** | Send regions to Unity as layered sounds and music, and go back to the session from Unity. Matched loudness, checks, batch renaming, and regions for sounds that are still missing |

### Every sound in one place

![The Library tab, with the variations of a footstep sound](AudioCenter/Documentation~/images/library.png)

### A few files, many variations

![A crate sound with a wood layer, and the randomness of each play](AudioCenter/Documentation~/images/variation.png)

### Music that reacts

![The music editor, with four layers and a curve for each](AudioCenter/Documentation~/images/music.png)

### A mixer with ducking

![The Mixer tab while the game runs](AudioCenter/Documentation~/images/mixer.png)

### Answers when something is silent

![The Live tab, showing which sounds were refused and why](AudioCenter/Documentation~/images/live.png)

### 2D and 3D demos, built with one click

![The 3D demo](AudioCenter/Documentation~/images/demo-3d.png)

## One line for programmers

```csharp
using AudioCenter;

[SerializeField] SoundEvent jump;

jump.Play(transform.position);
```

Clips, levels, variation, limits and distance stay with the audio person. Many sounds need no code at all: right-click in the Hierarchy and choose **Audio Center**.

## Status

Version 0.4 is an early release. Try it on a copy of your project first.

| | |
|---|---|
| Unity 6000.6 on Mac | Developed and tested here. 73 automated tests pass |
| Unity 6000.0 to 6000.5 | Should work, not tested yet |
| Mac and Web builds | Ran with version 0.1 |
| Windows, phones, consoles | Not tested yet |
| REAPER bridge on Mac | Every action was run in REAPER 7.86, and sounds, layers and music were sent to Unity 6000.6, changed and sent again |
| REAPER bridge on Windows | Not tested yet |

Tried it somewhere new? [Tell us what happened](https://github.com/GalAzu/AudioCenter/issues/new/choose), even if it just worked.

## Fork it

You're welcome to fork, change and ship it, in paid games too. Keep the licence text with the code. [CONTRIBUTING.md](CONTRIBUTING.md) explains how to open the project, run the tests and install from your own fork.

## In this repository

| Folder | What it is |
|---|---|
| `AudioCenter` | The package, with the REAPER scripts in `Reaper~` |
| `DevProject` | The Unity project used to develop it |
| `index.xml` | The list that ReaPack reads to install the REAPER scripts |

[MIT licence](LICENSE). Copyright (c) 2026 Gal Azulay.
