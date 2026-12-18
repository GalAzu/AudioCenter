using System;
using UnityEngine;

namespace AudioCenter
{
    /// <summary>
    /// Controls one playing sound. Always safe to use: once the sound has ended, every call does nothing,
    /// even if its voice now plays something else.
    /// </summary>
    public readonly struct SoundHandle : IEquatable<SoundHandle>
    {
        readonly Voice voice;
        readonly uint generation;

        internal SoundHandle(Voice voice)
        {
            this.voice = voice;
            generation = voice.Generation;
        }

        internal Voice Voice => voice != null && voice.Generation == generation && voice.InUse ? voice : null;

        /// <summary>True until the sound has fully ended, including its fade out. Also true for a loop that waits.</summary>
        public bool IsPlaying => Voice != null;
        /// <summary>True while a loop is silent because more important or louder sounds use every voice. It comes back by itself.</summary>
        public bool IsWaiting => Voice != null && voice.Waiting;
        public SoundEvent Sound => Voice?.Sound;

        /// <param name="fadeSeconds">Leave out to use the sound event's own fade.</param>
        public void Stop(float fadeSeconds = -1f) => Voice?.Stop(fadeSeconds);
        public void SetVolume(float gain) => Voice?.SetUserGain(Mathf.Clamp01(gain));
        public void SetPitch(float semitones) => Voice?.SetUserPitch(Decibels.SemitonesToPitch(semitones));
        public void SetPosition(Vector3 position) => Voice?.MoveTo(position);
        public void Follow(Transform target) => Voice?.FollowTarget(target);
        /// <summary>Sets a parameter for this sound only.</summary>
        public void SetParameter(AudioParameter parameter, float value) => Voice?.SetParameter(parameter, value);
        public void Pause() => Voice?.SetPaused(true, false);
        public void Resume() => Voice?.SetPaused(false, false);

        public bool Equals(SoundHandle other) => voice == other.voice && generation == other.generation;
        public override bool Equals(object obj) => obj is SoundHandle other && Equals(other);
        public override int GetHashCode() => ((voice != null ? voice.GetHashCode() : 0) * 397) ^ (int)generation;
    }
}
