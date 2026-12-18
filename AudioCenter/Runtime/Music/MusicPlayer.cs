using System;
using System.Collections.Generic;
using UnityEngine;

namespace AudioCenter
{
    /// <summary>Plays layered music on the audio clock, so changes land on the beat at any frame rate.</summary>
    public sealed class MusicPlayer
    {
        // Time Unity needs to prepare a scheduled sound.
        const double Lead = 0.12;

        internal sealed class Deck
        {
            public MusicTrack track;
            public AudioSource intro;
            public readonly List<AudioSource> layers = new List<AudioSource>();
            public readonly List<float> layerGain = new List<float>();
            public bool inUse, bodyStarted, hasEnd;
            public double refDsp, refBeat;          // Beat refBeat happens at time refDsp.
            public double fadeInAt, fadeInFor, endAt, fadeOutFor;
            public double introBeats, bodyBeats;
            public int silentFrames;

            public double BeatRate(float speed) => speed / track.SecondsPerBeat;
            public double BeatAt(double dsp, float speed) => refBeat + (dsp - refDsp) * BeatRate(speed);
            public double TimeOf(double beat, float speed) => refDsp + (beat - refBeat) / BeatRate(speed);

            public float FadeGain(double now)
            {
                float g = fadeInFor <= 0 ? 1f : Mathf.Clamp01((float)((now - fadeInAt) / fadeInFor));
                if (hasEnd && fadeOutFor > 0) g *= 1f - Mathf.Clamp01((float)((now - endAt) / fadeOutFor));
                return Mathf.Sqrt(g); // Equal power, so a crossfade has no dip in the middle.
            }
        }

        internal static readonly MusicPlayer Silent = new MusicPlayer();

        readonly Transform parent;
        readonly AudioRunner runner;
        readonly List<Deck> decks = new List<Deck>();
        Deck current, previous;
        float speed = 1f;
        bool paused;
        double pausedAt;
        int lastBeat = -1;

        /// <summary>How tense the music is, from 0 to 1. Each layer decides how it reacts.</summary>
        public float Intensity { get; set; }

        /// <summary>Raised on every beat, with the beat within the bar starting at 0.</summary>
        public event Action<int> Beat;

        MusicPlayer() { }
        internal MusicPlayer(Transform parent, AudioRunner runner) { this.parent = parent; this.runner = runner; }

        internal Deck Current => current;
        internal IReadOnlyList<Deck> Decks => decks;

        public bool IsPlaying => current != null && current.inUse && !current.hasEnd;
        public MusicTrack Track => IsPlaying ? current.track : null;
        internal AudioBus Bus => current == null ? runner != null ? runner.Settings.musicBus : null : BusOf(current.track);

        AudioBus BusOf(MusicTrack track) => track.bus != null ? track.bus : runner.Settings.musicBus;

        double Now => paused ? pausedAt : AudioSettings.dspTime;

        /// <summary>Beats since the track started, or 0 when nothing plays.</summary>
        public double BeatPosition => current == null || !current.inUse ? 0 : Math.Max(0, current.BeatAt(Now, speed));
        public int Bar => current == null ? 0 : (int)(BeatPosition / Mathf.Max(1, current.track.beatsPerBar));

        /// <summary>Playback speed. Pitch changes with it.</summary>
        public float Speed
        {
            get => speed;
            set
            {
                value = Mathf.Clamp(value, 0.25f, 3f);
                if (Mathf.Approximately(value, speed)) return;
                double now = Now;
                foreach (var d in decks)
                {
                    if (!d.inUse) continue;
                    if (now > d.refDsp)
                    {
                        d.refBeat = d.BeatAt(now, speed);
                        d.refDsp = now;
                    }
                }
                speed = value;
                foreach (var d in decks)
                {
                    if (!d.inUse) continue;
                    if (d.intro != null) d.intro.pitch = speed;
                    foreach (var s in d.layers) s.pitch = speed;
                    if (!d.bodyStarted && !paused) ScheduleBody(d);
                }
            }
        }

        /// <summary>Starts a track, using its own entry timing and crossfade.</summary>
        public void Play(MusicTrack track)
        {
            if (track != null) Play(track, track.enterSync, track.crossfade);
        }

        public void Play(MusicTrack track, MusicSync sync, float crossfade)
        {
            if (runner == null) return;
            if (track == null || track.BodySeconds <= 0)
            {
                Debug.LogWarning("Audio Center: this music track has no clips, so it makes no sound.", track);
                return;
            }
            if (IsPlaying && current.track == track) return;

            double now = Now, start = now + Lead;
            if (current != null && current.inUse && current.refDsp > now && current.refBeat == 0 && previous != null)
            {
                // The queued track has not started yet, so replace it and time the change from the one we hear.
                Release(current);
                current = previous;
                current.hasEnd = false;
                if (!current.inUse) current = null;
            }
            if (IsPlaying)
            {
                double beat = MusicClock.NextBoundary(current.BeatAt(start, speed), sync, current.track.beatsPerBar,
                    current.introBeats, current.bodyBeats, current.track.loop, current.track.exits);
                start = Math.Max(start, current.TimeOf(beat, speed));
                EndDeck(current, start, crossfade);
            }
            previous = current;
            current = StartDeck(track, start, previous != null && previous.inUse ? crossfade : 0f);
            lastBeat = -1;
        }

        public void Stop(float fadeSeconds = 1f)
        {
            foreach (var d in decks)
            {
                if (!d.inUse) continue;
                if (d.refDsp > Now && d.refBeat == 0) Release(d);
                else if (!d.hasEnd || d.endAt > Now) EndDeck(d, Now, fadeSeconds);
            }
        }

        /// <summary>Plays a short musical hit on the next beat or bar.</summary>
        public SoundHandle Stinger(SoundEvent sound, MusicSync sync = MusicSync.NextBeat)
        {
            if (runner == null || sound == null) return default;
            var options = PlayOptions.Default;
            if (IsPlaying && !paused)
            {
                double beat = MusicClock.NextBoundary(current.BeatAt(Now + Lead, speed), sync, current.track.beatsPerBar,
                    current.introBeats, current.bodyBeats, current.track.loop, current.track.exits);
                options.startDspTime = current.TimeOf(beat, speed);
            }
            return GameAudio.Play(sound, options);
        }

        // ---------- Decks ----------

        Deck StartDeck(MusicTrack track, double start, float fadeIn)
        {
            Deck deck = null;
            foreach (var d in decks) if (!d.inUse) { deck = d; break; }
            if (deck == null) decks.Add(deck = new Deck());

            deck.track = track;
            deck.inUse = true;
            deck.bodyStarted = deck.hasEnd = false;
            deck.refDsp = start;
            deck.refBeat = 0;
            deck.silentFrames = 0;
            deck.fadeInAt = start;
            deck.fadeInFor = fadeIn;
            deck.introBeats = track.IntroSeconds / track.SecondsPerBeat;
            deck.bodyBeats = track.BodySeconds / track.SecondsPerBeat;

            if (track.intro != null)
            {
                if (deck.intro == null) deck.intro = NewSource("Music Intro");
                Prepare(deck.intro, track, track.intro, false);
            }
            while (deck.layers.Count < track.layers.Count)
            {
                deck.layers.Add(NewSource("Music Layer"));
                deck.layerGain.Add(0f);
            }
            float intensity = CurrentIntensity(track);
            for (int i = 0; i < track.layers.Count; i++)
            {
                Prepare(deck.layers[i], track, track.layers[i].clip, track.loop);
                deck.layerGain[i] = Mathf.Clamp01(track.layers[i].intensity.Evaluate(intensity));
            }
            UpdateGains(deck, 0f);
            if (!paused)
            {
                if (track.intro != null) deck.intro.PlayScheduled(start);
                ScheduleBody(deck);
            }
            return deck;
        }

        AudioSource NewSource(string name)
        {
            var host = new GameObject(name);
            host.transform.SetParent(parent, false);
            var source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.priority = 0;
            source.spatialBlend = 0f;
            return source;
        }

        void Prepare(AudioSource source, MusicTrack track, AudioClip clip, bool loop)
        {
            source.clip = clip;
            source.loop = loop;
            source.pitch = speed;
            source.volume = 0f;
            var bus = BusOf(track);
            source.outputAudioMixerGroup = bus != null ? bus.ResolveMixerGroup() : null;
            if (clip != null && clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
        }

        void ScheduleBody(Deck deck)
        {
            double at = deck.TimeOf(deck.introBeats, speed);
            for (int i = 0; i < deck.track.layers.Count; i++)
            {
                if (deck.layers[i].clip == null) continue;
                deck.layers[i].Stop();
                deck.layers[i].PlayScheduled(at);
            }
        }

        /// <summary>
        /// A file replaced by a send from REAPER, or a change of headphones, silences a layer. It comes back in time
        /// with the music.
        /// </summary>
        void KeepPlaying(Deck deck, double now)
        {
            double start = deck.TimeOf(deck.introBeats, speed);
            bool silent = false;
            if (deck.bodyStarted && speed > 0f && now > start + Lead && !AudioListener.pause)
                for (int i = 0; i < deck.track.layers.Count && !silent; i++) silent = IsCutOff(deck, i, (now - start) * speed);
            if (!silent) { deck.silentFrames = 0; return; }
            if (++deck.silentFrames < 3) return;
            deck.silentFrames = -20;
            deck.bodyBeats = deck.track.BodySeconds / deck.track.SecondsPerBeat;
            double at = now + Lead;
            for (int i = 0; i < deck.track.layers.Count; i++)
            {
                double seconds = (at - start) * speed;
                if (!IsCutOff(deck, i, seconds)) continue;
                var source = deck.layers[i];
                source.Stop();
                source.timeSamples = (int)((long)(seconds * source.clip.frequency) % source.clip.samples);
                source.PlayScheduled(at);
            }
        }

        static bool IsCutOff(Deck deck, int layer, double seconds)
        {
            var source = deck.layers[layer];
            return source.clip != null && source.clip.samples > 0 && !source.isPlaying &&
                   source.clip.loadState != AudioDataLoadState.Failed && (source.loop || seconds < source.clip.length - 0.1);
        }

        void EndDeck(Deck deck, double at, float fade)
        {
            deck.hasEnd = true;
            deck.endAt = at;
            deck.fadeOutFor = Math.Max(0.01, fade); // A hundredth of a second avoids a click on a hard cut.
        }

        void Release(Deck deck)
        {
            deck.inUse = false;
            if (deck.intro != null) { deck.intro.Stop(); deck.intro.clip = null; }
            foreach (var s in deck.layers) { s.Stop(); s.clip = null; }
        }

        float CurrentIntensity(MusicTrack track) => track.intensityParameter != null
            ? track.intensityParameter.Normalize(track.intensityParameter.Value)
            : Mathf.Clamp01(Intensity);

        internal void Tick(float dt)
        {
            if (paused || runner == null) return;
            double now = AudioSettings.dspTime;
            foreach (var d in decks)
            {
                if (!d.inUse) continue;
                if (!d.bodyStarted && now >= d.TimeOf(d.introBeats, speed)) d.bodyStarted = true;
                bool faded = d.hasEnd && now >= d.endAt + d.fadeOutFor;
                bool finished = !d.track.loop && now >= d.TimeOf(d.introBeats + d.bodyBeats, speed) + 0.05;
                if (faded || finished) { Release(d); continue; }
                UpdateGains(d, dt);
                KeepPlaying(d, now);
            }
            if (!IsPlaying) return;

            // Queue the next track just before this one ends, so there is no gap.
            if (!current.track.loop)
            {
                double end = current.TimeOf(current.introBeats + current.bodyBeats, speed);
                var next = now >= end - 0.25 ? current.track.PickNext() : null;
                if (next != null)
                {
                    previous = current;
                    current = StartDeck(next, Math.Max(now, end), 0f);
                    previous.hasEnd = true;
                    previous.endAt = end + 1.0; // Let it ring out by itself.
                    previous.fadeOutFor = 0.01;
                    lastBeat = -1;
                    return;
                }
            }

            double beat = current.BeatAt(now, speed);
            if (beat >= 0 && (int)beat != lastBeat)
            {
                lastBeat = (int)beat;
                Beat?.Invoke(lastBeat % Mathf.Max(1, current.track.beatsPerBar));
            }
        }

        void UpdateGains(Deck deck, float dt)
        {
            var track = deck.track;
            float gain = deck.FadeGain(Now) * Decibels.ToLinear(track.volumeDb) * GameAudio.BusGain(BusOf(track));
            if (deck.intro != null) deck.intro.volume = gain;
            float intensity = CurrentIntensity(track);
            int count = Mathf.Min(track.layers.Count, deck.layers.Count);
            for (int i = 0; i < count; i++)
            {
                var layer = track.layers[i];
                float target = Mathf.Clamp01(layer.intensity.Evaluate(intensity));
                deck.layerGain[i] = track.layerFade <= 0f
                    ? target
                    : Mathf.MoveTowards(deck.layerGain[i], target, dt / track.layerFade);
                deck.layers[i].volume = gain * deck.layerGain[i] * Decibels.ToLinear(layer.volumeDb);
            }
        }

        internal void SetPaused(bool pause)
        {
            if (pause == paused || runner == null) return;
            double now = AudioSettings.dspTime;
            if (pause)
            {
                pausedAt = now;
                paused = true;
                foreach (var d in decks)
                {
                    if (!d.inUse) continue;
                    if (d.intro != null) d.intro.Pause();
                    foreach (var s in d.layers) s.Pause();
                }
                return;
            }
            // The audio clock kept running, so move every planned time forward by the length of the pause.
            paused = false;
            double shift = now - pausedAt;
            foreach (var d in decks)
            {
                if (!d.inUse) continue;
                bool introPending = d.intro != null && d.intro.clip != null && pausedAt < d.TimeOf(0, speed);
                d.refDsp += shift;
                d.fadeInAt += shift;
                d.endAt += shift;
                if (introPending) { d.intro.Stop(); d.intro.PlayScheduled(d.TimeOf(0, speed)); }
                else if (d.intro != null) d.intro.UnPause();
                if (!d.bodyStarted) ScheduleBody(d);
                else foreach (var s in d.layers) s.UnPause();
            }
        }

        internal float ReadPeak(Func<AudioSource, float> read)
        {
            float sum = 0f;
            foreach (var d in decks)
            {
                if (!d.inUse) continue;
                if (d.intro != null && d.intro.isPlaying) sum += read(d.intro);
                for (int i = 0; i < d.track.layers.Count && i < d.layers.Count; i++)
                    if (d.layers[i].isPlaying) sum += read(d.layers[i]);
            }
            return Mathf.Min(1f, sum);
        }
    }
}
