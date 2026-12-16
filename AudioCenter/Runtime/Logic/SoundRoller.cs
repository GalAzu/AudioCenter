using System;
using System.Collections.Generic;
using UnityEngine;

namespace AudioCenter
{
    /// <summary>One clip of a play: which clip, how loud, how high and when.</summary>
    internal struct PartPlan
    {
        public ClipEntry entry;   // Null when the sound uses a Random Container.
        public SoundLayer layer;  // Null for the main clips.
        public float db, semitones, delay, pan, lowPassHz, start;
    }

    /// <summary>
    /// Rolls every random choice for one play. The game and the Listen button share it, so a preview is
    /// never different from the game.
    /// </summary>
    internal sealed class SoundRoller
    {
        public const int MaxParts = 16;

        readonly ClipPicker main = new ClipPicker();
        readonly List<ClipPicker> layers = new List<ClipPicker>(0);

        /// <param name="exactStart">Skip the random delay, because the caller asked for an exact time.</param>
        /// <returns>How many parts to play. 0 when every chance failed or no clip can play.</returns>
        public int Roll(SoundEvent sound, PartPlan[] plan, Func<float> roll, bool exactStart = false)
        {
            while (layers.Count < sound.layers.Count) layers.Add(new ClipPicker());

            int count = 0;
            float time = exactStart ? 0f : Dice.Pick(sound.delay, sound.randomShape, roll);
            int repeats = sound.loop ? 1 : Mathf.Clamp(
                Mathf.RoundToInt(Mathf.Lerp(sound.repeats.x - 0.499f, sound.repeats.y + 0.499f, roll())), 1, MaxParts);
            float gapScale = 1f;

            for (int r = 0; r < repeats; r++)
            {
                if (r > 0)
                {
                    time += Mathf.Max(0.005f, Dice.Pick(sound.repeatGap, sound.randomShape, roll) * gapScale);
                    gapScale *= sound.repeatSpeedUp;
                }
                float db = Dice.Pick(sound.volumeDb, sound.randomShape, roll) + sound.repeatVolumeDb * r;
                float semitones = Dice.Pick(sound.pitch, sound.randomShape, roll) + sound.repeatPitch * r;
                float pan = Dice.Pick(sound.pan, sound.randomShape, roll);
                float hz = Dice.PickHz(sound.lowPassHz, sound.randomShape, roll);

                if (count < plan.Length && Pick(main, sound, sound.clips, sound.order, roll, out var entry))
                    plan[count++] = new PartPlan
                    {
                        entry = entry, db = db + (entry != null ? entry.volumeDb : 0f), semitones = semitones,
                        delay = time, pan = pan, lowPassHz = hz, start = sound.randomStart * roll()
                    };

                for (int i = 0; i < sound.layers.Count && count < plan.Length; i++)
                {
                    var layer = sound.layers[i];
                    if (layer == null || layer.muted) continue;
                    if (layer.timing == LayerTiming.FirstOnly && r > 0) continue;
                    if (layer.timing == LayerTiming.LastOnly && r < repeats - 1) continue;
                    if (layer.chance < 1f && roll() >= layer.chance) continue;
                    int index = layers[i].Next(layer.clips, layer.order, roll, sound.avoidLast);
                    if (index < 0) continue;
                    var clip = layer.clips[index];
                    plan[count++] = new PartPlan
                    {
                        entry = clip, layer = layer,
                        db = db + Dice.Pick(layer.volumeDb, sound.randomShape, roll) + clip.volumeDb,
                        semitones = (layer.sharePitch ? semitones : 0f) + Dice.Pick(layer.pitch, sound.randomShape, roll),
                        delay = time + Dice.Pick(layer.delay, sound.randomShape, roll),
                        pan = pan, lowPassHz = hz,
                        // A layer on top of a loop is usually a start noise, so only looping layers jump in.
                        start = sound.loop && !layer.loop ? 0f : sound.randomStart * roll()
                    };
                }
            }
            return count;
        }

        static bool Pick(ClipPicker picker, SoundEvent sound, List<ClipEntry> clips, PlayOrder order,
            Func<float> roll, out ClipEntry entry)
        {
            entry = null;
            if (sound.container != null) return true;
            int index = picker.Next(clips, order, roll, sound.avoidLast);
            if (index < 0) return false;
            entry = clips[index];
            return true;
        }
    }
}
