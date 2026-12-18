# Working with REAPER

Mark a region in REAPER, name it, press **Send**. It becomes a sound or a piece of music in Unity, with its variations, layers, loop and levels in place. Change it and send again: the same clip is replaced, and nothing in the game that uses it breaks.

![A REAPER session with named regions for footsteps, a door, a click, ambience and music](images/reaper-session.png)

It works on plain REAPER, with no extensions to install.

> **Tested** in REAPER 7.86 on a Mac with Unity 6000.6. **Not tested on Windows yet.** If you try it there, please [tell us how it went](https://github.com/GalAzu/AudioCenter/issues/new/choose).

**On this page:** [Connect](#connect) · [Your first sounds](#your-first-sounds) · [The panel](#the-panel) · [Names](#names) · [Layered sounds](#layered-sounds) · [Music](#music) · [Back in Unity](#back-in-unity) · [Every action](#every-action) · [When something is wrong](#when-something-is-wrong) · [Good to know](#good-to-know)

## Connect

You do this once.

1. In Unity, choose **Tools > Audio Center > Open Audio Center**, open the **Reaper** tab and press **Connect REAPER**. This copies the scripts into REAPER. If you agree, it also adds one line to REAPER's startup script, so that REAPER listens for Unity whenever it is open.
2. Restart REAPER.
3. In REAPER, open the action list (press **?**), search for `Audio Center` and run **Audio Center - Panel**.

If the actions are not in the list, choose **New action > Load ReaScript**, go to `Scripts/AudioCenter` in REAPER's resource folder, and load the files that start with `Audio Center`.

For a portable REAPER, press **Choose folder** in Unity first.

**With ReaPack:** import `https://raw.githubusercontent.com/GalAzu/AudioCenter/main/index.xml`. You still need to press Connect once in each Unity project, so that REAPER knows about it.

## Your first sounds

From an empty session to sounds in Unity. Keep Unity open while you do it.

**1. Save the session.** Keep it outside Unity's `Assets` folder. Unity remembers where it is, so it can bring you back.

**2. Add tracks.** In the panel, press **Tools > Set up tracks for game audio**. You get one coloured track for each bus in Unity, and a Music folder with a track for each layer. You can also skip this and use your own tracks.

**3. Make the sounds.** Place four footsteps on the Effects track, with a gap between them. Edit, process and layer them as you like. What you hear is what gets sent, with every plug-in on the track and the master.

**4. Make regions.** Select the four items and press **Regions** in the panel. Type `step_grass`. You get `step_grass_01` to `step_grass_04`. Items that touch or overlap share one region.

**5. Check.** Press **Check**. It finds cut tails, empty regions, double names and loops that drift off the beat.

![The panel with eight new regions](images/reaper-panel-new.png)

**6. Send.** Press **Send changed**. The first time, it asks which Unity project this session belongs to.

**7. Listen in Unity.** The sounds appear in the **Reaper** tab, under Arrivals. The four footsteps are now one sound called *Step grass*, with four variations and its level already set.

![Arrivals in Unity: music with two layers, ambience, a click, a door and four footsteps](images/reaper-arrivals.png)

**8. Change something.** Go back to REAPER, edit the second footstep and press **Send changed** again. Only that one is sent, and it replaces the old file.

## The panel

![The panel after a few edits](images/reaper-panel.png)

The panel lists every region in the session. The colour on the left is the kind of sound, and the word on the right says where it stands:

| | |
|---|---|
| **New** | Unity doesn't have it yet |
| **Changed** | The region, an item, a plug-in or a level changed since you sent it |
| **In Unity** | Unity has this version |
| **Look** | Something needs fixing. Hold the mouse over the row to read what |

- **Click** a row to pick it. **Cmd** or **Ctrl** adds to the pick, **Shift** takes a range. Send and the tools then work on those rows only.
- **▶** plays the region. **Double-click** zooms to it.
- **Right-click** to send, rename or show one region.
- Click the **project name** at the top to send to another Unity project.
- **Tools > Dock this panel** puts it in REAPER's docker.

## Names

The name of a region decides what it becomes:

| Region | Becomes |
|---|---|
| `step_grass_01`, `step_grass_02` | One sound with two variations |
| `ui_click` | A sound on the UI bus |
| `vo_guard_hello` | A line of speech |
| `amb_forest` | An ambience loop |
| `mus_battle` | Music, with the tempo and time signature of the session |
| Anything else | A sound effect |

Each kind gets its own loudness on the way out, so footsteps match footsteps and clicks match clicks. Change the targets in Unity, in the **Reaper** tab under **Levels for each kind of sound**. The whole team shares them.

![Levels and names in the Reaper tab](images/reaper.png)

If Unity already has a sound with that name, the region joins it instead of making a second one.

## Layered sounds

Put the parts of an effect on tracks or folders named `@swing`, `@metal` and `@tail`. A region over them, `sword_01`, sends each part as its own file, and Unity plays them together.

- Make more regions, `sword_02` and `sword_03`, and every layer gets three variations. Unity picks each layer separately, so 3 + 3 + 3 files give 27 different swords.
- The first layer, from the top of the track list, becomes the main clips of the sound. The others become its layers.
- Anything in the region that is not on an `@` track is left out. The panel warns you about it.
- Layers are not matched to a loudness, because that would change the balance between them.

## Music

1. Set the tempo of the session.
2. Put each layer on its own track or folder, named `@drums`, `@bass` and so on.
3. Make one region over the whole piece and name it `mus_battle`. End it exactly on a bar.
4. Is there an intro? Put the cursor where the loop begins and choose **Tools > Add loop marker at cursor**. What comes before it plays once.
5. Put the cursor on good moments to leave the music and choose **Tools > Add exit cue at cursor**. In Unity, set the next track to enter on **Next Cue** and it waits for one of them.
6. Send.

In the session at the top of this page, `mus_battle` arrives as a four-second intro and a loop with two layers, Drums and Bass, at 120 bpm with one exit cue. How loud each layer is at each intensity is [set in Unity](Manual.md#music).

A region named `mus_battle@drums` sends only that layer, from the track or folder named `drums`.

### Music written in another DAW

Compose in Cubase, Logic or anything else, and let REAPER deliver it.

1. In your DAW, set the locators to the piece: from its first bar to the bar where the loop ends.
2. Export one file for each layer into an empty folder. In Cubase that is **File > Export > Audio Mixdown** with **Channel Batch Export**, ticking the group or instrument channels that are your layers. Names like `Battle - Drums.wav` and `Battle - Bass.wav` work best. A full mix beside them is recognized and left out.
3. Put the tempo in the folder name, like `Battle 120bpm`, and it is filled in for you.
4. In REAPER choose **Tools > Import stems as music** and pick any one of the files.
5. Check the name, tempo, time signature, intro bars and how often to place exit cues, then press OK.

Each stem goes on its own `@` track, and one region covers the piece, ending on its last whole bar. It goes after everything else in the session, starting on a bar, with the tempo you gave. A reverb tail past the last bar stays outside the region. The files are copied next to the session, so the export folder can be emptied.

When the music changes, export again and import with the same name. The new audio replaces the old in place. The region grows or shrinks to the new length, and your loop marker and exit cues stay. A layer that is no longer in the export is pointed out, not deleted. Then send changed.

## Back in Unity

Everything is in the **Reaper** tab.

- **Arrivals** shows each delivery and plays it. If you renamed a region, it offers to rename the sound as well.
- **Edit in REAPER** opens the session at that region. It is also on each sound, in its right-click menu and on music tracks.
- **Still silent** lists sounds that have no audio yet, and makes a named, empty region for each in REAPER. Use it when the programmer made the list of sounds first.
- **Play session** records what plays in the game, then lays it out in REAPER on one track for each bus. Use it to mix against real gameplay.

## Every action

All of them are in REAPER's action list, so you can give them shortcuts or toolbar buttons. Their names start with **Audio Center -**.

| Action | Does |
|---|---|
| **Panel** | Lists the regions, shows what is new or changed, plays and sends them |
| **Listen for Unity** | Lets Unity open sessions and ask for sounds. It runs by itself if you agreed to that when connecting |
| **Send changed regions to Unity** | Sends what is new or changed |
| **Send selected regions to Unity** | Sends the selected regions, those in the time selection, or the one under the cursor |
| **Send all regions to Unity** | Sends everything again |
| **Create regions from selected items** | One named region for each group of touching items, numbered if there are several |
| **Number selected regions as variations** | `door`, `door`, `door` becomes `door_01`, `door_02`, `door_03` |
| **Rename regions** | Finds and replaces text, and adds text before or after. Numbers and layers stay in place |
| **Check regions** | Lists what would cause trouble in Unity |
| **Add loop marker at cursor** | Marks where the loop of a music region begins |
| **Add exit cue at cursor** | Marks a good moment to leave the music |
| **Import stems as music** | Lays out stems from another DAW as one piece of music, or replaces the audio of a piece already there |
| **Set up tracks for game audio** | Adds tracks that match the buses in Unity. Your own tracks stay as they are |
| **Choose Unity project** | Changes where this session sends to |

## When something is wrong

| You see | Try |
|---|---|
| Nothing arrives in Unity | Keep Unity open, and look at the project name at the top of the panel. It must be the project you have open |
| The panel says **No Unity project yet** | Press **Connect REAPER** in the Unity project, then click the top of the panel |
| *was not sent, because it is silent* | A track is muted, or the audio files are missing. The old version in Unity is kept |
| *A track is soloed* | Only that track would be heard in Unity. Turn solo off, unless you mean it |
| *cuts off the last … of an item* | The region ends before the sound does. Make it longer |
| *loops after 7.93 bars* | The music region does not end on a bar, so changes would drift off the beat |
| *has items outside its "@" tracks* | Move them to an `@` track, or they are left out |
| **Edit in REAPER** opens the session but not the region | REAPER isn't listening. Run **Audio Center - Listen for Unity** |
| **Update the scripts** shows in the Reaper tab | Audio Center in Unity is newer than its scripts in REAPER. Press it, then restart REAPER |

## Good to know

- Your render settings are saved before each send and put back after it.
- Volume, pitch, limits and distance set in Unity are kept when you send again. Tempo and cues change only if they changed in REAPER.
- You can switch to Unity while REAPER is still sending. Only one send runs at a time.
- You can send while the game plays in the Editor. A loop starts again with its new audio, music comes back in time, and a short sound that was playing ends.
- Some plug-ins change their own settings as they play. Their regions show **Changed** once more after a send, then Audio Center learns which plug-ins do this. From then on it watches only the controls of those plug-ins. If you load another file or sample inside one, use **Send selected regions to Unity**.
- Clips arrive as 24-bit WAV in `Assets/AudioCenter/Reaper`. Move or rename them as you like. Use Git LFS for them if you use Git.
- Deleting a region in REAPER deletes nothing in Unity.
- If a delivery cannot be brought in, its files are kept in `Library/AudioCenter/Failed`.
- REAPER and Unity must be on the same computer.
- For variation, try Unity first: [random pitch, volume, filter and more](Manual.md) on each play cost no extra files.
