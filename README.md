# Audio Center

**Game audio for Unity 6 that a sound designer can run without waiting for a programmer.** 2D and 3D, with visual editors, layered music, live profiling and a bridge to REAPER. It uses Unity's own audio only: no middleware and nothing to buy. MIT licence.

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

To stay on one version, add it to the end of the address: `?path=/AudioCenter#v0.4.0`

## What you can do

| | |
|---|---|
| **Sounds** | Variations, layers, bursts, random volume, pitch, pan, start and filter, slow movement, limits, cooldowns, distance curves, walls that muffle |
| **Music** | Layers that follow intensity, intros, changes on the beat or bar, exit cues, stingers |
| **Mix** | Buses, ducking, mix states such as Underwater, volume sliders that save |
| **World** | Emitters, zones, random ambience, footsteps that follow the ground |
| **Speech** | A dialogue queue with captions |
| **Find problems** | See what played and what was refused, and why. Check memory, import settings and loudness |
| **REAPER** | Send regions to Unity as layered sounds and music, and go back to the session from Unity. Humanize, scatter, split, trim, loop and match loudness |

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

Version 0.3 is an early release. Try it on a copy of your project first.

| | |
|---|---|
| Unity 6000.6 on Mac | Developed and tested here. 53 automated tests pass |
| Unity 6000.0 to 6000.5 | Should work, not tested yet |
| Mac and Web builds | Ran with version 0.1 |
| Windows, phones, consoles | Not tested yet |
| REAPER bridge | The Unity side was tested with a simulated delivery. The scripts were run against a stand-in for REAPER. **They have not been run inside REAPER yet** |

Tried it somewhere new? [Tell us what happened](https://github.com/GalAzu/AudioCenter/issues/new/choose), even if it just worked.

## Fork it

You're welcome to fork, change and ship it, in paid games too. Keep the licence text with the code. [CONTRIBUTING.md](CONTRIBUTING.md) explains how to open the project, run the tests and install from your own fork.

## In this repository

| Folder | What it is |
|---|---|
| `AudioCenter` | The package |
| `DevProject` | The Unity project used to develop it |
| `Unity`, `Fmod+Unity` | Older example scripts, kept for reference. Audio Center replaces the Unity ones |

[MIT licence](LICENSE). Copyright (c) 2026 Gal Azulay.
