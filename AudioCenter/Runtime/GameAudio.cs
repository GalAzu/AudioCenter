using System;
using UnityEngine;

namespace AudioCenter
{
    public readonly struct Caption
    {
        public readonly string Text;
        public readonly SoundEvent Sound;
        /// <summary>Length in seconds, or 0 when it loops.</summary>
        public readonly float Duration;
        public Caption(string text, SoundEvent sound, float duration)
        { Text = text; Sound = sound; Duration = duration; }
    }

    /// <summary>The main entry point. Nothing to place in a scene: it starts by itself on first use.</summary>
    public static class GameAudio
    {
        static AudioRunner runner;
        static bool quitting;

        /// <summary>Raised when a sound with caption text starts.</summary>
        public static event Action<Caption> CaptionStarted;

        internal static AudioRunner RunnerOrNull => runner;

        static AudioRunner Runner
        {
            get
            {
                if (runner != null) return runner;
                if (quitting || !Application.isPlaying) return null;
                var host = new GameObject("Audio Center");
                UnityEngine.Object.DontDestroyOnLoad(host);
                return runner = host.AddComponent<AudioRunner>();
            }
        }

        // Runs on every Play, including when domain reload is turned off.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            runner = null;
            quitting = false;
            CaptionStarted = null;
            CenterPanning = false;
            Application.quitting -= OnQuitting;
            Application.quitting += OnQuitting;
        }

        static void OnQuitting() => quitting = true;

        internal static void RunnerDestroyed(AudioRunner gone) { if (runner == gone) runner = null; }

        // ---------- Sounds ----------

        public static SoundHandle Play(SoundEvent sound) => Play(sound, PlayOptions.Default);

        public static SoundHandle Play(SoundEvent sound, in PlayOptions options)
        {
            if (sound == null)
            {
                Debug.LogWarning("Audio Center: Play was called with no sound event. Check the field on the caller.");
                return default;
            }
            var r = Runner;
            return r == null ? default : r.Play(sound, options);
        }

        /// <param name="sound">Null stops every sound. Music is separate.</param>
        public static void StopAll(SoundEvent sound = null, float fadeSeconds = -1f)
        {
            if (runner != null) runner.StopAll(sound, null, fadeSeconds);
        }

        public static void StopBus(AudioBus bus, float fadeSeconds = -1f)
        {
            if (runner != null && bus != null) runner.StopAll(null, bus, fadeSeconds);
        }

        public static int CountPlaying(SoundEvent sound) => runner == null ? 0 : runner.CountPlaying(sound);

        // ---------- Music and dialogue ----------

        public static MusicPlayer Music => Runner != null ? runner.Music : MusicPlayer.Silent;
        public static DialoguePlayer Dialogue => Runner != null ? runner.Dialogue : DialoguePlayer.Silent;

        // ---------- Mix ----------

        public static float GetBusVolume(AudioBus bus) => Runner != null ? runner.GetBus(bus).volume : 1f;

        /// <summary>Sets and saves the player's volume.</summary>
        public static void SetBusVolume(AudioBus bus, float volume, bool save = true)
        {
            if (bus == null || Runner == null) return;
            volume = Mathf.Clamp01(volume);
            runner.GetBus(bus).volume = volume;
            runner.RefreshGains();
            if (save) PlayerPrefs.SetFloat(bus.SaveKey, volume);
        }

        public static bool GetBusMuted(AudioBus bus) => Runner != null && runner.GetBus(bus).muted;

        /// <summary>Muting keeps the volume, so unmuting returns to it.</summary>
        public static void SetBusMuted(AudioBus bus, bool muted)
        {
            if (bus == null || Runner == null) return;
            runner.GetBus(bus).muted = muted;
            runner.RefreshGains();
        }

        /// <summary>The level of a bus right now, with ducking and mix states. Use it for audio played elsewhere.</summary>
        public static float BusGain(AudioBus bus) => Runner != null ? runner.BusGain(bus) : 1f;

        public static void PushState(MixState state) { if (state != null && Runner != null) runner.PushState(state); }
        public static void PopState(MixState state) { if (state != null && runner != null) runner.PopState(state); }
        public static bool IsStateActive(MixState state) => runner != null && runner.IsStateActive(state);

        // ---------- Game state ----------

        /// <summary>Pauses sounds on buses that pause with the game.</summary>
        public static bool Paused
        {
            get => runner != null && runner.Paused;
            set { if (Runner != null) runner.RequestPause(value); }
        }

        /// <summary>Plays positioned sounds in the centre, for players who hear with one ear. Distance still works.</summary>
        public static bool CenterPanning { get; set; }

        /// <summary>The point sounds are heard from. Found automatically if not set.</summary>
        public static Transform Listener
        {
            get => Runner != null ? runner.Listener : null;
            set { if (Runner != null) runner.Listener = value; }
        }

        public static float GetParameter(AudioParameter parameter) =>
            parameter == null ? 0f : Runner != null ? runner.GetParameter(parameter) : parameter.defaultValue;

        public static void SetParameter(AudioParameter parameter, float value)
        {
            if (parameter != null && Runner != null) runner.SetParameter(parameter, value);
        }

        internal static string GetSelected(SoundSwitch from) =>
            runner != null && runner.Selected.TryGetValue(from, out string name) ? name : null;

        internal static void SetSelected(SoundSwitch from, string name) { if (Runner != null) runner.Selected[from] = name; }

        internal static void OcclusionSettings(out float db, out float hz)
        {
            db = runner.Settings.occludedDb;
            hz = runner.Settings.occludedLowPassHz;
        }

        internal static void RaiseCaption(SoundEvent sound, Voice voice)
        {
            float length = sound.loop || voice.Clip == null ? 0f : voice.Clip.length;
            CaptionStarted?.Invoke(new Caption(sound.caption, sound, length));
        }
    }
}
