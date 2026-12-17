# Get started

From an empty project to a scene you can hear. You won't need to write code.

## 1. Install

You need Unity 6000.0 or newer, and [Git](https://git-scm.com) on your computer.

In Unity, open **Window > Package Management > Package Manager**, press **+**, choose **Install package from git URL**, and paste:

```
https://github.com/GalAzu/AudioCenter.git?path=/AudioCenter
```

The setup window opens when Unity finishes. To open it again later, choose **Tools > Audio Center > Setup**.

## 2. Choose 2D or 3D

![Setup step 1](images/setup-1-game.png)

This only sets how new sounds start out. You can mix both in one project.

## 3. Make the mixer

![Setup step 2](images/setup-2-mixer.png)

A bus is a group of sounds with one volume. Press **Create and continue**.

## 4. Bring in your audio

![Setup step 3](images/setup-3-audio.png)

Put your files in the Project window, then drag them into the box. File names do the sorting:

| Files | Become |
|---|---|
| `Step_01`, `Step_02`, `Step_03` | One sound with three variations |
| `Battle_drums`, `Battle_bass`, of equal length | One music track with two layers |

No audio yet? Press **Continue**. The demo makes its own.

## 5. Connect REAPER, if you use it

![Setup step 4](images/setup-4-reaper.png)

Press **Connect REAPER**, then restart REAPER. If it says that REAPER was not found, start REAPER once, or choose its folder if it is a portable install.

After that, a region you name and send in REAPER is a sound in Unity. [Send your first sounds from REAPER](Reaper.md#your-first-sounds)

Skip this step if you don't use REAPER.

## 6. Hear it

![Setup step 5](images/setup-5-try.png)

Press **Make the 2D demo** or **Make the 3D demo**, then press Play in Unity. Walk with WASD, the arrow keys, or by clicking the ground.

![The 2D demo](images/demo-2d.png)

Things to try:

- Walk from the grass to the stone path. The footsteps change.
- Walk behind the wall. The fire sounds muffled.
- Step on the red ground. The music builds.
- Press **40 at once**. The limits keep it from becoming noise.

## 7. Put a sound in your own scene

1. Open **Tools > Audio Center > Open Audio Center**.
2. In **Library**, press **New sound event** and drop in your clips.
3. Press **Listen** until it feels right.
4. In your scene, add a **Sound Trigger** to an object and choose the sound.

For a fire or a river, right-click in the Hierarchy, choose **Audio Center**, and add an emitter.

## If you hear nothing

Open the **Live** tab and press Play. It lists each sound that was refused, with the reason.

![Live tab](images/live.png)

If the sound isn't listed at all, nothing asked it to play. Check the trigger.

Next: [the manual](Manual.md).
