# Roomtone

**Game audio for Unity 6 that a sound designer can run without waiting for a programmer.** 2D and 3D, with visual editors, layered music, live profiling and a bridge to REAPER. It uses Unity's own audio only: no middleware and nothing to buy. MIT licence.

[Get started](Roomtone/Documentation~/Getting-started.md) · [Manual](Roomtone/Documentation~/Roomtone.md) · [REAPER](Roomtone/Documentation~/Reaper.md) · [Contribute](CONTRIBUTING.md) · [Changes](Roomtone/CHANGELOG.md)

![The Library tab, with the variations of a footstep sound](Roomtone/Documentation~/images/library.png)

## Install

You need Unity 6000.0 or newer, and [Git](https://git-scm.com) on your computer.

1. In Unity, open **Window > Package Management > Package Manager**.
2. Press **+** and choose **Install package from git URL**.
3. Paste this and press **Install**:

```
https://github.com/GalAzu/AudioManagersForAll.git?path=/Roomtone
```

The setup window opens by itself. It makes your mixer, brings in your audio and can build a playable demo. The [illustrated guide](Roomtone/Documentation~/Getting-started.md) shows each step.

To stay on one version, add it to the end of the address: `?path=/Roomtone#v0.2.0`

## What you can do

| | |
|---|---|
| **Sounds** | Variations, random volume and pitch, limits, cooldowns, distance curves, walls that muffle |
| **Music** | Layers that follow intensity, intros, changes on the beat or bar, exit cues, stingers |
| **Mix** | Buses, ducking, mix states such as Underwater, volume sliders that save |
| **World** | Emitters, zones, random ambience, footsteps that follow the ground |
| **Speech** | A dialogue queue with captions |
| **Find problems** | See what played and what was refused, and why. Check memory, import settings and loudness |
| **REAPER** | Send regions to Unity as sounds and music, and go back to the session from Unity |

### Music that reacts

![The music editor, with four layers and a curve for each](Roomtone/Documentation~/images/music.png)

### A mixer with ducking

![The Mixer tab while the game runs](Roomtone/Documentation~/images/mixer.png)

### Answers when something is silent

![The Live tab, showing which sounds were refused and why](Roomtone/Documentation~/images/live.png)

### 2D and 3D demos, built with one click

![The 3D demo](Roomtone/Documentation~/images/demo-3d.png)

## One line for programmers

```csharp
using Roomtone;

[SerializeField] SoundEvent jump;

jump.Play(transform.position);
```

Clips, levels, variation, limits and distance stay with the audio person. Many sounds need no code at all: right-click in the Hierarchy and choose **Roomtone**.

## Status

Version 0.2 is an early release. Try it on a copy of your project first.

| | |
|---|---|
| Unity 6000.6 on Mac | Developed and tested here. 53 automated tests pass |
| Unity 6000.0 to 6000.5 | Should work, not tested yet |
| Mac and Web builds | Ran with version 0.1 |
| Windows, phones, consoles | Not tested yet |
| REAPER bridge | The Unity side was tested with a simulated delivery. **The scripts have not been run inside REAPER yet** |

Tried it somewhere new? [Tell us what happened](https://github.com/GalAzu/AudioManagersForAll/issues/new/choose), even if it just worked.

## Fork it

You're welcome to fork, change and ship it, in paid games too. Keep the licence text with the code. [CONTRIBUTING.md](CONTRIBUTING.md) explains how to open the project, run the tests and install from your own fork.

## In this repository

| Folder | What it is |
|---|---|
| `Roomtone` | The package |
| `DevProject` | The Unity project used to develop it |
| `Unity`, `Fmod+Unity` | Older example scripts, kept for reference. Roomtone replaces the Unity ones |

[MIT licence](LICENSE). Copyright (c) 2026 Gal Azulay.
