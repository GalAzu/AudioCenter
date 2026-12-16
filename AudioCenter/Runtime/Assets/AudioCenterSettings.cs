using System.Collections.Generic;
using UnityEngine;

namespace AudioCenter
{
    /// <summary>Project settings. The setup wizard creates this in a Resources folder. Optional.</summary>
    public sealed class AudioCenterSettings : ScriptableObject
    {
        public const string ResourceName = "AudioCenterSettings";

        [Tooltip("Used by sounds that have no bus.")]
        public AudioBus defaultBus;
        [Tooltip("Used by music tracks that have no bus.")]
        public AudioBus musicBus;
        [Tooltip("Every bus in the project, in mixer order.")]
        public List<AudioBus> buses = new List<AudioBus>();

        [Header("Voices")]
        [Tooltip("Most sounds that play at once. Keep it at or below Max Real Voices in Project Settings > Audio.")]
        [Range(8, 128)] public int maxVoices = 32;
        [Tooltip("Created at startup, so the first sounds cost nothing extra.")]
        [Range(0, 128)] public int prewarmVoices = 16;

        [Header("Pause")]
        [Tooltip("Pauses sounds when Time.timeScale is 0. Buses can opt out.")]
        public bool pauseWithTimeScale = true;

        [Header("Occlusion")]
        public LayerMask occluders = 1;
        [Range(-40f, 0f)] public float occludedDb = -8f;
        [Range(200f, 22000f)] public float occludedLowPassHz = 1200f;
        [Tooltip("Raycasts per frame, shared by all sounds.")]
        [Range(1, 32)] public int occlusionChecksPerFrame = 4;
    }
}
