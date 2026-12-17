# Audio Center

Game audio for Unity 6, built so a sound designer can do the work without waiting for a programmer. 2D and 3D. Plain Unity audio: no middleware, no paid packages. MIT.

![Unity with the 3D demo playing and Audio Center docked beside it](Documentation~/images/editor.png)

![The Library tab](Documentation~/images/library.png)

## Install

In Unity, open **Window > Package Management > Package Manager > + > Install package from git URL** and paste:

```
https://github.com/GalAzu/AudioCenter.git?path=/AudioCenter
```

Needs Unity 6000.0 or newer.

## Start

![Setup](Documentation~/images/setup-5-try.png)

The setup window opens by itself the first time. You can open it again from **Tools > Audio Center > Setup**.

1. Choose 2D or 3D.
2. Create the mixer.
3. Drag in your audio. `Step_01`, `Step_02`, `Step_03` become one sound with three variations. Stems of equal length become one layered music track.
4. Connect REAPER, if you use it.
5. Build the 2D or 3D demo and press Play.

After that, everything is in **Tools > Audio Center > Open Audio Center** (Ctrl/Cmd + Shift + M).

![3D demo](Documentation~/images/demo-3d.png)

## What each tab does

| Tab | Use it to |
|---|---|
| **Library** | Make, tune and listen to sounds and music |
| **Mixer** | Set levels, mute, solo, duck one bus under another, build mix states |
| **Live** | See what is playing, what was refused and why, while the game runs |
| **Check** | Find missing clips, wasted memory and wrong import settings, and fix most of them with one click. Compare the loudness of every sound |
| **Reaper** | Bring in regions from REAPER, and send sounds back to their session |

## From REAPER to the game

Name a region `step_grass_01`, press Send, and it is a variation of the Step Grass sound in Unity. `mus_battle` arrives as music with its tempo, layers, intro and exit cues. Tracks named `@body` and `@tail` become layers of one sound. Send again and the same clips are replaced. **Edit in REAPER** takes you back from the sound to its region.

![The Audio Center panel in REAPER, showing what is new, changed or already in Unity](Documentation~/images/reaper-panel.png)

Tested in REAPER 7.86 on a Mac, and not on Windows yet. [Set it up and send your first sounds](Documentation~/Reaper.md)

## Add sound with no code

Right-click in the Hierarchy and choose **Audio Center**, or add one of these components:

| Component | For |
|---|---|
| Sound Trigger | Hits, pickups, doors, anything that happens |
| Sound Emitter | Fires, rivers, machines |
| Random Ambience | Birds, drips, distant thunder |
| Audio Zone | Changing ambience, music or mix inside an area |
| Footsteps | Steps that follow the ground material |
| Music Starter | Music that starts with the scene |
| UI Sound, Volume Slider, Caption Label | Menus, options screens, captions |

## Add sound with code

```csharp
using AudioCenter;

[SerializeField] SoundEvent jump;

jump.Play(transform.position);
```

The programmer makes that one call. Clips, levels, variation, limits and distance stay with the audio person.

[Illustrated guide](Documentation~/Getting-started.md) · [Full manual](Documentation~/Manual.md) · [REAPER](Documentation~/Reaper.md) · [Changes](CHANGELOG.md) · [Licence](LICENSE.md)
