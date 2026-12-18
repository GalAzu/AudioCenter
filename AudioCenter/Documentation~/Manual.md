# Audio Center manual

New here? Begin with [Get started](Getting-started.md).

- [The pieces](#the-pieces)
- [Sounds](#sounds)
- [Music](#music)
- [REAPER](#reaper)
- [Mixing](#mixing)
- [Surfaces, ambience and zones](#surfaces-ambience-and-zones)
- [Dialogue and captions](#dialogue-and-captions)
- [2D and 3D](#2d-and-3d)
- [Finding problems](#finding-problems)
- [Memory and voices](#memory-and-voices)
- [Code](#code)
- [Limits](#limits)

## The pieces

| Asset | What it is |
|---|---|
| Sound Event | One thing that can be heard, with its variations |
| Sound Switch | Picks one of several Sound Events by name or game value |
| Music Track | An optional intro and one or more layers that loop together |
| Audio Bus | A group of sounds with one volume |
| Mix State | A temporary mix, such as Underwater or Low Health |
| Audio Parameter | A number from the game, such as speed or health, that can change a sound |
| Surface Set | Which sound belongs to which ground |
| Sound Bank | A list of sounds to load and unload together |

They are ordinary files in your project, so they work with version control and can be moved or renamed safely.

## Sounds

![Library](images/library.png)

Press **Listen** to hear a sound as the game would play it. Press again for the next variation.

- **Play order**: *Random No Repeat* suits most effects. *Shuffle* plays every clip once before any returns. *Sequence* goes top to bottom.
- **Volume and Pitch** are ranges. Each play picks a value between the two ends.
- **Limits** stop pile-ups. Forty explosions in one frame become a few. Choose how many copies may play, and which one gives way.
- **Cooldown** is the shortest time between two plays.
- **Parameters** connect a game value to volume, pitch or a low-pass filter through a curve you draw.

### Layers, randomness, bursts and movement

A few files can sound like many. These are in the inspector of every Sound Event. The **× 10** button plays ten in a row, so you hear the range.

![Layers and randomness](images/variation.png)

- **Layers** play together with the main clips, and each picks its own clip. A body, a metal ring and a tail with three clips each give 27 combinations. A layer can have its own level, pitch, delay and chance, and can follow a game value. The number of combinations is shown.
- **Randomness** sets how far each play moves in volume, pitch, left and right, start point and filter. Start with *Subtle*, *Natural* or *Wild*. *Copy* and *Paste* carry the settings to another sound. Spread decides whether large changes are as likely as small ones, or rare.
- **Chance** lets a sound stay silent sometimes. **Delay** starts it a little late.
- **Do not repeat last** keeps the most recent clips out of the draw.
- **Burst** plays a sound several times in a row: automatic weapons, a handful of coins, rubble.
- **Movement** lets volume and pitch wander slowly while a loop plays, so that wind and engines never stand still.
- **Far away, cut above** makes distant sounds duller, as air does.

![Burst and movement](images/movement.png)

**Sound Switch** is one call that plays different sounds: by a name, such as the weapon in hand, or by a game value, such as low, medium and high speed. Make one with **Create > Audio Center > Sound Switch**, then use it in place of a Sound Event.

You can also use a Unity **Audio Random Container** in place of the clip list.

## Music

![Music](images/music.png)

Set the tempo and beats per bar first. Changes land on the beat or bar only if these are right.

- **Layers** start together and stay in time. Each has a curve that says how loud it is at each intensity, from calm (0) to full (1).
- **Intro** plays once, then the layers loop with no gap.
- **Enter** decides when a new track takes over: at once, on the next beat, on the next bar, at the next exit cue, or at the end of the current track.
- **Exit cues** are moments, counted in beats, where a track can be left without it sounding cut. Add them on the track, or as `exit` markers in REAPER.
- **Or one of these** lists more tracks that may follow. One is picked at random, so long sessions do not repeat in a fixed order.
- **Stingers** are short sounds placed on the beat.

Export all layers at the same length and sample rate, ending exactly on a bar. **Check** tells you when they do not match.

## REAPER

Regions can be sent from REAPER as sounds and music, replaced in place, and opened again from Unity.

![The Audio Center panel in REAPER](images/reaper-panel.png)

- **Names decide.** `step_grass_01` is a variation of Step Grass, `ui_` goes to the UI bus, `mus_` is music.
- **Tracks named `@something`** become layers, for sounds and for music.
- **The panel** shows what is new, what changed and what Unity already has.
- **The Reaper tab** in Unity lists what arrived, sets the loudness of each kind of sound, and asks REAPER for sounds that are still silent.

The full guide, with a first session step by step: [Working with REAPER](Reaper.md)

## Mixing

![Mixer](images/mixer.png)

Fader moves made in Play mode are kept. Mute and solo are not.

- **Make room for other sounds** lowers a bus while another one plays. This is ducking.
- **Mix states** change several buses at once and fade back when switched off. Several can be on together.
- The player's own volume is stored apart from your mix, so your balance stays as you set it.
- A bus can also send to a group in a Unity Audio Mixer if you want reverb or other effects.

## Surfaces, ambience and zones

**Footsteps** finds what is under the character and asks the Surface Set which sound to play. It can match a physics material, a tag, a terrain layer or a tile. It counts distance walked, or you can call `Step` from an animation event.

**Random Ambience** plays sounds at random times and places around the listener. Give it several sounds, and set how often they play, how many may sound at once, and how near, far, high and low they may be.

**Audio Zone** needs a collider with **Is Trigger** on. It can change ambience, music, music intensity and mix while the player is inside. The player object needs the tag set on the zone, which is `Player` by default.

## Dialogue and captions

Lines wait their turn instead of talking over each other. `GameAudio.Dialogue.Say(line)` adds one to the queue. A line can also interrupt, or be skipped when someone is already speaking.

Write a caption on any sound event and the **Caption Label** component shows it. To draw your own, use `GameAudio.CaptionStarted`.

## 2D and 3D

Set **Where it is heard** on each sound:

| | Distance | Direction |
|---|---|---|
| Flat | None | None |
| 2D world | From X and Y. Camera depth is ignored | Left and right |
| 3D world | Full | All around |

**Occlusion** muffles a sound when a collider stands between it and the listener. Triggers do not count, and neither does a collider that the listener or the sound is inside.

Put **Audio Center Listener** on the object that has your Audio Listener. It is optional, and saves Audio Center a scene search. To hear from the character and not the camera, move the Audio Listener to the character.

## Finding problems

![Live](images/live.png)

- **Live** lists every sound that played or was refused, with the reason: cooldown, too many copies, out of range, no free voice. Start here when you cannot hear something.
- **Check** looks through the project and the open scene. Its fixes change import settings and can be undone by changing the setting back.
- **Loudness**, in the Check tab, measures your sounds and compares each one with the others on its bus. **Even out** matches the variations of one sound, so no footstep jumps out.

![Loudness](images/loudness.png)
- **Unity's Mute Audio** button silences the whole Editor. Audio Center shows a warning while it is on.

## Memory and voices

- Short effects: loaded into memory. Long music and ambience: compressed or streamed. **Check** flags the ones that are wrong.
- Sounds placed in the world should be mono. They use half the memory.
- **Sound Bank** with the **Sound Bank Loader** component loads a level's sounds when needed and releases them afterwards. Turn off **Preload Audio Data** on those clips.
- When every voice is busy, a more important sound takes the place of a less important one. Set this with **Priority**.
- A loop that loses its voice isn't gone. It waits in silence, and fades back in when a voice is free or the player comes nearer. The **Live** tab shows it as *waiting for a voice*. Short sounds that lose their voice end there.
- The same goes for a loop on an object that has **too many copies**: the nearest ones are heard, the others wait.

## Code

```csharp
using AudioCenter;

SoundHandle engine = engineLoop.PlayAttached(transform);
engine.SetParameter(speed, 12f);
engine.Stop(0.5f);

GameAudio.Music.Play(battle);
GameAudio.Music.Intensity = 0.7f;
GameAudio.Music.Stinger(victory, MusicSync.NextBar);
GameAudio.Music.Beat += beat => Flash();

GameAudio.PushState(underwater);
GameAudio.PopState(underwater);

GameAudio.Paused = true;
GameAudio.SetBusVolume(musicBus, 0.8f);
GameAudio.Dialogue.Say(line, DialogueMode.Interrupt);
```

`engine.IsWaiting` tells you that a loop has no voice right now.

A `SoundHandle` is always safe to use. Once its sound ends, calls on it do nothing, even if the voice is now playing something else.

## Limits

- Filters do not work in Unity Web builds, so occlusion there lowers the level and does not change the tone. Mixer effects do not work there either.
- Unity has no loudness (LUFS) meter for games. The meters show peaks.
- There is no reverb editor. Use Unity's Reverb Zones or an Audio Mixer group.
