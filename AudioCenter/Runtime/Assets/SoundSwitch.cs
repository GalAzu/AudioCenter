using System;
using System.Collections.Generic;
using UnityEngine;

namespace AudioCenter
{
    /// <summary>
    /// One call, different sounds. Picks a sound event by name (weapon, character, material) or by a game value
    /// (low, medium or high speed). Every method also works from a UnityEvent.
    /// </summary>
    [CreateAssetMenu(menuName = "Audio Center/Sound Switch", order = 1)]
    public sealed class SoundSwitch : ScriptableObject
    {
        [Serializable]
        public sealed class Case
        {
            public string name = "";
            [Tooltip("Used from this game value upwards. Only counts when a parameter is set.")]
            public float from;
            public SoundEvent sound;
        }

        [Tooltip("Optional. Picks the case by this game value instead of by name.")]
        public AudioParameter parameter;
        public List<Case> cases = new List<Case>();
        [Tooltip("Played when no case fits.")]
        public SoundEvent fallback;

        /// <summary>The case that Play uses. Starts as the first one, every time the game starts.</summary>
        public string Selected => GameAudio.GetSelected(this) ?? (cases.Count > 0 ? cases[0].name : "");

        public void Select(string caseName) => GameAudio.SetSelected(this, caseName);

        /// <summary>The sound that Play would use now.</summary>
        public SoundEvent Current => parameter != null ? ForValue(GameAudio.GetParameter(parameter)) : ForName(Selected);

        public SoundEvent ForName(string caseName)
        {
            foreach (var c in cases)
                if (c.sound != null && string.Equals(c.name, caseName, StringComparison.OrdinalIgnoreCase)) return c.sound;
            return fallback;
        }

        public SoundEvent ForValue(float value)
        {
            Case best = null;
            foreach (var c in cases)
                if (c.sound != null && value >= c.from && (best == null || c.from > best.from)) best = c;
            return best != null ? best.sound : fallback;
        }

        public SoundHandle Play() => Play(PlayOptions.Default);
        public SoundHandle Play(Vector3 position) => Play(PlayOptions.At(position));
        public SoundHandle PlayAttached(Transform target) => Play(PlayOptions.On(target));
        public SoundHandle Play(in PlayOptions options)
        {
            var sound = Current;
            return sound != null ? GameAudio.Play(sound, options) : default;
        }

        // UnityEvents only list methods that return nothing.
        public void PlayNow() => Play();
        public void PlayOn(Transform target) => PlayAttached(target);
    }
}
