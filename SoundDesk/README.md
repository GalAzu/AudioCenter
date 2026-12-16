# SoundDesk

Game audio for Unity 6, built so a sound designer can do the work without waiting for a programmer. 2D and 3D. Plain Unity audio: no middleware, no paid packages. MIT.

![Library](Documentation~/images/library.png)

## Install

In Unity, open **Window > Package Management > Package Manager > + > Install package from git URL** and paste:

```
https://github.com/GalAzu/AudioManagersForAll.git?path=/SoundDesk
```

Needs Unity 6000.0 or newer.

## Start

The setup window opens by itself the first time. You can open it again from **Tools > SoundDesk > Setup**.

1. Choose 2D or 3D.
2. Create the mixer.
3. Drag in your audio. `Step_01`, `Step_02`, `Step_03` become one sound with three variations. Stems of equal length become one layered music track.
4. Build the 2D or 3D demo and press Play.

After that, everything is in **Tools > SoundDesk > Open SoundDesk** (Ctrl/Cmd + Shift + M).

## What each tab does

| Tab | Use it to |
|---|---|
| **Library** | Make, tune and listen to sounds and music |
| **Mixer** | Set levels, mute, solo, duck one bus under another, build mix states |
| **Live** | See what is playing, what was refused and why, while the game runs |
| **Check** | Find missing clips, wasted memory and wrong import settings, and fix most of them with one click |

## Add sound with no code

Right-click in the Hierarchy and choose **SoundDesk**, or add one of these components:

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
using SoundDesk;

[SerializeField] SoundEvent jump;

jump.Play(transform.position);
```

The programmer makes that one call. Clips, levels, variation, limits and distance stay with the audio person.

[Full manual](Documentation~/SoundDesk.md) · [Changes](CHANGELOG.md) · [Licence](LICENSE.md)
