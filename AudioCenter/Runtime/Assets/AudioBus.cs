using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace AudioCenter
{
    /// <summary>Lowers this bus while another bus is making sound.</summary>
    [Serializable]
    public sealed class DuckRule
    {
        [Tooltip("The bus that pushes this one down, such as Dialogue.")]
        public AudioBus whenPlaying;
        [Range(-40f, 0f)] public float amountDb = -12f;
        [Min(0f)] public float attack = 0.1f;
        [Min(0f)] public float release = 0.5f;
    }

    /// <summary>A group of sounds with one volume, such as Music or Effects. Works with or without an AudioMixer.</summary>
    [CreateAssetMenu(menuName = "Audio Center/Bus", order = 1)]
    public sealed class AudioBus : ScriptableObject
    {
        [Tooltip("Leave empty for the top bus.")]
        public AudioBus parent;
        public Color color = new Color(0.31f, 0.55f, 0.62f);
        [Tooltip("The designer's level for this bus, in dB. Player settings are applied on top.")]
        [Range(-60f, 0f)] public float levelDb;
        [Tooltip("Most sounds that may play on this bus at once. 0 means no limit.")]
        [Min(0)] public int maxVoices;
        [Tooltip("Turn off for UI and menu music, so they keep playing while the game is paused.")]
        public bool pausesWithGame = true;
        public List<DuckRule> ducking = new List<DuckRule>();
        [Tooltip("Optional. Sends this bus through a mixer group for effects. Volume does not need it.")]
        public AudioMixerGroup mixerGroup;
        [Tooltip("Name used to save the player's volume. Set when the asset is created, so renaming is safe.")]
        public string saveKey;

        /// <summary>The player's volume, from 0 to 1.</summary>
        public float Volume
        {
            get => GameAudio.GetBusVolume(this);
            set => GameAudio.SetBusVolume(this, value);
        }

        public bool Muted
        {
            get => GameAudio.GetBusMuted(this);
            set => GameAudio.SetBusMuted(this, value);
        }

        public string SaveKey => "AudioCenter.Volume." + (string.IsNullOrEmpty(saveKey) ? name : saveKey);

        // Kept from here on, so renaming the bus later does not lose players' volumes.
        void OnValidate()
        {
            if (string.IsNullOrEmpty(saveKey)) saveKey = name;
        }

        /// <summary>The nearest mixer group, looking up through the parents.</summary>
        internal AudioMixerGroup ResolveMixerGroup()
        {
            var bus = this;
            for (int depth = 0; bus != null && depth < 16; depth++, bus = bus.parent)
                if (bus.mixerGroup != null) return bus.mixerGroup;
            return null;
        }

        internal bool IsInside(AudioBus other)
        {
            var bus = this;
            for (int depth = 0; bus != null && depth < 16; depth++, bus = bus.parent)
                if (bus == other) return true;
            return false;
        }
    }
}
