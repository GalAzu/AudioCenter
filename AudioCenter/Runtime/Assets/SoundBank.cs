using System.Collections.Generic;
using UnityEngine;

namespace AudioCenter
{
    /// <summary>Sounds that are loaded and unloaded together, such as everything for one level.</summary>
    [CreateAssetMenu(menuName = "Audio Center/Sound Bank", order = 6)]
    public sealed class SoundBank : ScriptableObject
    {
        public List<SoundEvent> sounds = new List<SoundEvent>();

        /// <summary>Loads clip data now, so the first play does not stutter or arrive late.</summary>
        public void Load()
        {
            foreach (var sound in sounds)
                if (sound != null)
                    foreach (var entry in sound.AllClips)
                        if (entry.clip != null && entry.clip.loadState == AudioDataLoadState.Unloaded)
                            entry.clip.LoadAudioData();
        }

        /// <summary>Stops these sounds and frees their clip data.</summary>
        public void Unload()
        {
            foreach (var sound in sounds)
            {
                if (sound == null) continue;
                sound.StopAll(0f);
                foreach (var entry in sound.AllClips)
                    if (entry.clip != null) entry.clip.UnloadAudioData();
            }
        }
    }
}
