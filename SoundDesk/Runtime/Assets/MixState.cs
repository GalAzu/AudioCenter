using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace SoundDesk
{
    /// <summary>A temporary mix, such as Low Health, Underwater or Menu Open.</summary>
    [CreateAssetMenu(menuName = "SoundDesk/Mix State", order = 4)]
    public sealed class MixState : ScriptableObject
    {
        [Serializable]
        public struct BusChange
        {
            public AudioBus bus;
            [Range(-60f, 0f)] public float changeDb;
        }

        public List<BusChange> changes = new List<BusChange>();
        [Min(0f)] public float fadeIn = 0.3f;
        [Min(0f)] public float fadeOut = 0.5f;
        [Tooltip("Optional. Mixer effects to blend to while this state is on.")]
        public AudioMixerSnapshot snapshot;
        [Tooltip("Optional. Mixer snapshot to return to.")]
        public AudioMixerSnapshot snapshotAfter;

        public bool Active => AudioDesk.IsStateActive(this);
        /// <summary>Turns the state on. Calls are counted, so two sources can hold it at once.</summary>
        public void Push() => AudioDesk.PushState(this);
        public void Pop() => AudioDesk.PopState(this);
    }
}
