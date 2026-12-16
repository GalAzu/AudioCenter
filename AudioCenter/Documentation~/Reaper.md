# Working with REAPER

Mark a region in REAPER, name it, press **Send**. It becomes a sound or a piece of music in Unity, with its variations, layers, loop and levels in place. Send it again and the same clip is replaced, so nothing that uses it breaks.

> **Status: new.** The scripts were checked against REAPER's documentation, but they have not been run inside REAPER yet. The Unity side was checked with a simulated delivery. Try it on a copy of your session first, and please report what you find.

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
| `mus_battle@drums` | One layer of that music, from the track or folder named `drums` |

Inside a music region:

- Name tracks or folders `@drums`, `@bass` and so on. A region called `mus_battle` then sends each one as its own layer.
- A marker named `loop` sets where the loop begins. What comes before it plays once, as the intro.
- Markers named `exit` are good moments to leave. Set the next track to **enter on Next Cue** and it waits for one.

## Actions

| Action | Does |
|---|---|
| Panel | Lists the regions, shows what is new or changed, sends and plays them |
| Send changed / selected / all regions | Sends without opening the panel |
| Create regions from selected items | One named region for each group of overlapping items |
| Make variations of selected items | Copies with small random changes, each in a numbered region |
| Number selected regions as variations | Gives them one name and numbers |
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
