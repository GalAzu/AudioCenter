using System;
using System.Collections.Generic;
using UnityEngine;

namespace AudioCenter
{
    /// <summary>Which repeats of a burst a layer joins.</summary>
    public enum LayerTiming { EveryRepeat, FirstOnly, LastOnly }

    /// <summary>More clips that play together with the main ones, such as the body, the sweetener and the tail of a shot.</summary>
    [Serializable]
    public sealed class SoundLayer
    {
        public string name = "Layer";
        public bool muted;
        public List<ClipEntry> clips = new List<ClipEntry>();
        public PlayOrder order = PlayOrder.RandomNoRepeat;
        [Tooltip("Level of this layer, picked between these on every play.")]
        public Vector2 volumeDb;
        [Tooltip("Extra pitch for this layer, picked between these.")]
        public Vector2 pitch;
        [Tooltip("The layer also gets the pitch that was picked for the whole sound.")]
        public bool sharePitch = true;
        [Tooltip("Seconds after the start of the sound, picked between these.")]
        public Vector2 delay;
        [Tooltip("How often this layer joins in.")]
        [Range(0f, 1f)] public float chance = 1f;
        [Tooltip("Keeps looping when the sound loops. Turn off for a start noise on top of a loop.")]
        public bool loop = true;
        [Tooltip("For bursts: play on every repeat, only the first, or only the last.")]
        public LayerTiming timing = LayerTiming.EveryRepeat;
        [Tooltip("Optional. A game value that fades this layer in and out.")]
        public AudioParameter parameter;
        [Tooltip("Left to right is the game value from its minimum to its maximum. 0 is silent, 1 is full level.")]
        public AnimationCurve blend = AnimationCurve.Linear(0f, 0f, 1f, 1f);
    }
}
