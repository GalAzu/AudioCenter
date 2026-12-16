# Working with REAPER

Mark a region in REAPER, name it, press **Send**. It becomes a sound or a piece of music in Unity, with its variations, layers, loop and levels in place. Send it again and the same clip is replaced, so nothing that uses it breaks.

> **Status: new.** The scripts were checked against REAPER's documentation, and their logic was run against a stand-in for REAPER, but they have not been run inside REAPER itself yet. The Unity side was checked with a simulated delivery. Try it on a copy of your session first, and please report what you find.

It uses only REAPER itself. Your render settings are saved before each send and put back after it.

## Connect

1. In Unity, open **Tools > Audio Center > Open Audio Center**, then the **Reaper** tab, and press **Connect REAPER**. This copies the scripts into REAPER's folder. If you agree, it also adds one line to `Scripts/__startup.lua`, so that REAPER listens for Unity whenever it starts.
2. Restart REAPER. Or load `Audio Center - Listen for Unity.lua` from `Scripts/AudioCenter` with **Actions > New action > Load ReaScript**, and run it.
3. Run **Audio Center - Panel** from the action list. It can be docked.

For a portable REAPER, press **Choose folder** first.

ReaPack users can import `https://raw.githubusercontent.com/GalAzu/AudioCenter/main/index.xml` instead of step 1. You still need to press Connect once in each Unity project, so that REAPER knows about it.

## Name your regions

![Levels and names in the Reaper tab](images/reaper.png)

| Region | Becomes |
|---|---|
| `step_grass_01`, `step_grass_02` | One sound with two variations |
| `ui_click` | A sound on the UI bus |
| `vo_guard_hello` | A line of speech |
| `amb_forest` | An ambience loop |
| `mus_battle` | Music, with the tempo and time signature of the session |
| `sword_01` with tracks named `@swing` and `@metal` | One sound with two layers. Each layer picks its own variation |
| `mus_battle@drums` | One layer of that music, from the track or folder named `drums` |

Inside a music region:

- Name tracks or folders `@drums`, `@bass` and so on. A region called `mus_battle` then sends each one as its own layer.
- A marker named `loop` sets where the loop begins. What comes before it plays once, as the intro.
- Markers named `exit` are good moments to leave. Set the next track to **enter on Next Cue** and it waits for one.

## Layered sounds

Put the parts of an effect on tracks or folders named `@swing`, `@metal` and `@tail`. A region over them sends each part as its own file, and Unity plays them together.

- Make more regions, `sword_02` and `sword_03`, and every layer gets three variations. Unity picks each layer separately, so 3 + 3 + 3 files give 27 different swords.
- The first layer, from the top of the track list, becomes the main clips of the sound. The others become its layers.
- Anything in the region that is not on an `@` track is left out. The panel warns you about it.
- Layers are not matched to a loudness, because that would change the balance between them.

## Humanize

Select items and run **Humanize selected items**, or press **Humanize** in the panel. Set how far volume, pitch, timing, left and right, start and length may move, or start from *Subtle*, *Natural* or *Wild*.

- **Humanize** changes the selected items. Press it again for another try. Every try starts from the original, so changes never add up.
- **Put back** returns the items to how they were. It works while the window is open. After that, use Undo.
- **Make variations** adds changed copies at the end of the session, each in a numbered region, ready to send as one sound. If an item has several takes, each copy uses the next one.
- **Scatter** fills a stretch of time with changed copies of the selected sounds: birds, drips, debris, a crowd.
- Space plays and stops. Enter presses Humanize. Esc closes the window.

**REAPER or Unity?** Unity can already change volume, pitch, timing, start, filter and panning on every play, from one file. Use that first: it costs no memory and never repeats. Use Humanize for what Unity cannot do well: pitch without a change of speed, reversed copies, different edits and takes, and beds that you want to mix by hand.

## Prepare a recording

1. **Split recording into sounds** cuts a long take at its silences and gives each sound a numbered region. Microphones that lie over each other are cut in the same places.
2. **Trim silence of selected items** removes silence at both ends and adds short fades against clicks.
3. **Match loudness of selected items** brings them to one loudness, or to each other, with the take volume. It stays 1 dB under the ceiling.
4. **Space items evenly** puts the same gap after each sound. Regions and their markers move along.
5. **Make seamless loop** rebuilds a texture so that its end runs into its start, with a crossfade in the middle. It suits wind, rain and engines, and not music.

Every step is one Undo.

## Actions

| Action | Does |
|---|---|
| Panel | Lists the regions, shows what is new or changed, sends and plays them |
| Send changed / selected / all regions | Sends without opening the panel |
| Create regions from selected items | One named region for each group of overlapping items |
| Humanize selected items | Opens the Humanize window |
| Make variations of selected items | Opens the same window |
| Split recording, Trim silence, Match loudness, Space items, Make seamless loop | See [Prepare a recording](#prepare-a-recording) |
| Number selected regions as variations | Gives them one name and numbers |
| Rename regions | Finds and replaces text, and adds text around names. Numbers and layers stay in place |
| Check regions | Finds cut tails, empty regions, double names and loops that drift off the beat |
| Add loop marker / exit cue at cursor | Adds the markers described above |
| Set up tracks for game audio | Adds tracks that match the buses |
| Choose Unity project | Changes where this session sends to |

## In Unity

- **Arrivals** shows each delivery and plays it. If you renamed a region, it offers to rename the sound as well.
- **Edit in REAPER**, on a sound, its right-click menu or a music track, opens the session at that region. If REAPER is not listening, the session opens without moving to the region.
- **Still silent** lists sounds that have no audio, and makes a named, empty region for each in REAPER.
- **Play session** records what plays in the game, then lays it out in REAPER on one track for each bus.
- **Levels** sets how loud each kind of sound leaves REAPER. It is saved in `ProjectSettings/AudioCenterReaper.json`, for the whole team.

## Good to know

- Volume, pitch, limits and distance set in Unity are kept when you send again. Tempo and cues change only if they changed in REAPER.
- Keep sessions outside the `Assets` folder. Unity remembers the path to them relative to the project.
- Clips arrive as 24-bit WAV in `Assets/AudioCenter/Reaper`. Move or rename them as you like. Use Git LFS for them if you use Git.
- Deleting a region in REAPER deletes nothing in Unity.
- If a delivery cannot be brought in, its files are kept in `Library/AudioCenter/Failed`.
- REAPER and Unity must be on the same computer.
