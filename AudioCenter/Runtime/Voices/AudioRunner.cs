using System.Collections.Generic;
using UnityEngine;

namespace AudioCenter
{
    /// <summary>Owns the voices and updates them once per frame. Created on demand and kept between scenes.</summary>
    [AddComponentMenu(""), DefaultExecutionOrder(10000)]
    internal sealed class AudioRunner : MonoBehaviour
    {
        const float StealFade = 0.015f;
        const int FadeHeadroom = 16;
        const int RecordCapacity = 512;

        sealed class ActiveState { public MixState state; public int holds; public float weight; }

        public AudioCenterSettings Settings { get; private set; }
        public MusicPlayer Music { get; private set; }
        public DialoguePlayer Dialogue { get; private set; }

        public readonly List<Voice> Active = new List<Voice>(64);
        public readonly List<BusState> Buses = new List<BusState>(16);
        public readonly Dictionary<SoundEvent, EventState> Events = new Dictionary<SoundEvent, EventState>(128);
        public readonly Dictionary<SoundSwitch, string> Selected = new Dictionary<SoundSwitch, string>(8);
        public readonly PlayRecord[] Records = new PlayRecord[RecordCapacity];
        public int RecordCount;
        public bool Metering;
        public int PeakVoices;
        public int VoicesCreated => created;

        readonly Stack<Voice> free = new Stack<Voice>(64);
        readonly Dictionary<AudioBus, BusState> busLookup = new Dictionary<AudioBus, BusState>(16);
        readonly Dictionary<AudioParameter, float> parameters = new Dictionary<AudioParameter, float>(32);
        readonly List<ActiveState> states = new List<ActiveState>(8);
        readonly float[] meterBuffer = new float[256];
        readonly System.Func<float> roll = Roll;
        readonly PartPlan[] plan = new PartPlan[SoundRoller.MaxParts];

        Transform listener;
        bool requestedPause, pausedNow, anySolo;
        double nextListenerSearch;
        int created, occlusionCursor;

        // Random.value can return exactly 1.
        static float Roll() => Mathf.Min(Random.value, 0.999999f);

        void Awake()
        {
            Settings = Resources.Load<AudioCenterSettings>(AudioCenterSettings.ResourceName);
            if (Settings == null) Settings = ScriptableObject.CreateInstance<AudioCenterSettings>();
            foreach (var bus in Settings.buses) if (bus != null) GetBus(bus);
            Music = new MusicPlayer(transform, this);
            Dialogue = new DialoguePlayer();
            for (int i = 0; i < Settings.prewarmVoices; i++) free.Push(CreateVoice());
            // Lists that grow during play would allocate, so size them once here.
            Active.Capacity = Mathf.Max(Active.Capacity, Settings.maxVoices + FadeHeadroom);
        }

        Voice CreateVoice() => new Voice(transform, ++created);

        // ---------- Playing ----------

        public SoundHandle Play(SoundEvent sound, in PlayOptions options)
        {
            var state = GetEvent(sound);
            var bus = sound.bus != null ? sound.bus : Settings.defaultBus;
            double now = Time.unscaledTimeAsDouble;

            if (!sound.HasSound)
            {
                if (!state.warned)
                    Debug.LogWarning($"Audio Center: '{sound.name}' has no clips, so it makes no sound.", sound);
                state.warned = true;
                return Refuse(sound, state, PlayResult.NoClip);
            }
            if (pausedNow && PausesWithGame(bus) && !sound.loop) return Refuse(sound, state, PlayResult.GamePaused);
            if (now - state.lastPlay < sound.cooldown) return Refuse(sound, state, PlayResult.Cooldown);
            if (sound.probability < 1f && Roll() >= sound.probability)
                return Refuse(sound, state, PlayResult.Probability);

            var ear = Listener;
            if (sound.skipOutOfRange && !sound.loop && sound.container == null && options.hasPosition &&
                options.follow == null && sound.space != SpaceMode.Flat && ear != null)
            {
                var offset = options.position - ear.position;
                if (sound.space == SpaceMode.World2D) offset.z = 0f;
                if (offset.sqrMagnitude >= sound.maxDistance * sound.maxDistance)
                    return Refuse(sound, state, PlayResult.OutOfRange);
            }

            // Roll before anything is stolen, so a play that fails its chance costs nothing.
            bool exact = options.startDspTime > AudioSettings.dspTime;
            int parts = DropSilentLayers(sound, state.roller.Roll(sound, plan, roll, exact));
            if (parts == 0)
                return Refuse(sound, state, sound.clips.Count > 0 || sound.layers.Count == 0 ? PlayResult.NoClip : PlayResult.Probability);

            bool stole = false;
            if (sound.maxInstances > 0 && state.playing >= sound.maxInstances)
            {
                if (sound.whenFull == LimitAction.RejectNew) return Refuse(sound, state, PlayResult.InstanceLimit);
                FindVictim(sound, null, sound.whenFull, (int)sound.priority)?.Stop(StealFade);
                stole = true;
            }
            var limited = FullBus(bus);
            if (limited != null)
            {
                var victim = FindVictim(null, limited, LimitAction.StealQuietest, (int)sound.priority);
                if (victim == null) return Refuse(sound, state, PlayResult.BusLimit);
                victim.Stop(StealFade);
                stole = true;
            }
            if (PlayingCount() >= Settings.maxVoices)
            {
                var victim = FindVictim(null, null, LimitAction.StealQuietest, (int)sound.priority);
                if (victim == null) return Refuse(sound, state, PlayResult.NoFreeVoice);
                victim.Stop(StealFade);
                stole = true;
            }

            Voice voice = null;
            double start = exact ? options.startDspTime : AudioSettings.dspTime;
            for (int i = 0; i < parts; i++)
            {
                // Extra layers and repeats never steal. When voices run out they are simply left out.
                if (i > 0 && PlayingCount() >= Settings.maxVoices) break;
                var part = TakeVoice();
                bool later = exact || plan[i].delay > 0f;
                part.Begin(sound, bus, plan[i], options, ear, later ? start + plan[i].delay : 0.0, voice);
                voice ??= part;
                Active.Add(part);
                if (pausedNow && PausesWithGame(bus)) part.SetPaused(true, true);
            }

            state.lastPlay = now;
            state.plays++;
            CountVoices();
            state.peak = Mathf.Max(state.peak, state.playing);
            PeakVoices = Mathf.Max(PeakVoices, PlayingCount());
            Record(sound, voice.Clip, stole ? PlayResult.PlayedAfterSteal : PlayResult.Played);
            if (!string.IsNullOrEmpty(sound.caption)) GameAudio.RaiseCaption(sound, voice);
            return new SoundHandle(voice);
        }

        /// <summary>A one-shot layer that its game value keeps silent does not need a voice.</summary>
        int DropSilentLayers(SoundEvent sound, int count)
        {
            if (sound.loop) return count;
            int kept = 0;
            for (int i = 0; i < count; i++)
            {
                var layer = plan[i].layer;
                if (layer != null && layer.parameter != null &&
                    layer.blend.Evaluate(layer.parameter.Normalize(GetParameter(layer.parameter))) <= 0.001f) continue;
                plan[kept++] = plan[i];
            }
            return kept;
        }

        SoundHandle Refuse(SoundEvent sound, EventState state, PlayResult reason)
        {
            state.refused++;
            Record(sound, null, reason);
            return default;
        }

        void Record(SoundEvent sound, AudioClip clip, PlayResult result) =>
            Records[RecordCount++ % RecordCapacity] = new PlayRecord
            { time = Time.unscaledTimeAsDouble, sound = sound, clip = clip, result = result };

        Voice TakeVoice()
        {
            if (free.Count > 0) return free.Pop();
            if (created < Settings.maxVoices + FadeHeadroom) return CreateVoice();
            // Every spare voice is in a short steal fade. Cut the oldest one.
            for (int i = 0; i < Active.Count; i++)
            {
                if (!Active[i].Stopping) continue;
                var voice = Active[i];
                voice.End();
                Active.RemoveAt(i);
                return voice;
            }
            return CreateVoice();
        }

        /// <summary>Picks the voice to give up. Never one that matters more than the new sound.</summary>
        Voice FindVictim(SoundEvent sound, AudioBus bus, LimitAction rule, int priority)
        {
            Voice best = null;
            foreach (var v in Active)
            {
                if (!v.InUse || v.Stopping || v.Lead != null) continue;
                if (sound != null && v.Sound != sound) continue;
                if (bus != null && (v.Bus == null || !v.Bus.IsInside(bus))) continue;
                int p = (int)v.Sound.priority;
                if (p < priority) continue;
                if (best == null) { best = v; continue; }
                int bestPriority = (int)best.Sound.priority;
                if (p != bestPriority) { if (p > bestPriority) best = v; continue; }
                bool better = rule switch
                {
                    LimitAction.StealQuietest => v.GroupAudibility < best.GroupAudibility,
                    LimitAction.StealFarthest => v.Distance > best.Distance,
                    _ => v.StartedAt < best.StartedAt
                };
                if (better) best = v;
            }
            return best;
        }

        AudioBus FullBus(AudioBus bus)
        {
            for (int depth = 0; bus != null && depth < 16; depth++, bus = bus.parent)
                if (bus.maxVoices > 0 && GetBus(bus).voices >= bus.maxVoices) return bus;
            return null;
        }

        int PlayingCount()
        {
            int count = 0;
            foreach (var v in Active) if (v.InUse && !v.Stopping) count++;
            return count;
        }

        void CountVoices()
        {
            foreach (var pair in Events) pair.Value.playing = 0;
            foreach (var b in Buses) b.voices = 0;
            foreach (var v in Active)
            {
                // Layers and repeats belong to one sound, so limits count them once.
                if (!v.InUse || v.Stopping || v.Lead != null) continue;
                GetEvent(v.Sound).playing++;
                var bus = v.Bus;
                for (int depth = 0; bus != null && depth < 16; depth++, bus = bus.parent) GetBus(bus).voices++;
            }
            if (Music != null && Music.IsPlaying)
            {
                var bus = Music.Bus;
                for (int depth = 0; bus != null && depth < 16; depth++, bus = bus.parent) GetBus(bus).voices++;
            }
        }

        public void StopAll(SoundEvent sound, AudioBus bus, float fade)
        {
            foreach (var v in Active)
                if (v.InUse && (sound == null || v.Sound == sound) &&
                    (bus == null || (v.Bus != null && v.Bus.IsInside(bus)))) v.Stop(fade);
            CountVoices();
        }

        public int CountPlaying(SoundEvent sound)
        {
            int count = 0;
            foreach (var v in Active) if (v.InUse && !v.Stopping && v.Lead == null && v.Sound == sound) count++;
            return count;
        }

        // ---------- Per frame ----------

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            UpdatePause();
            UpdateStates(dt);
            CountVoices();
            UpdateBuses(dt);
            UpdateOcclusion();

            var ear = Listener;
            for (int i = Active.Count - 1; i >= 0; i--)
            {
                var voice = Active[i];
                if (voice.Tick(dt, ear)) continue;
                Active.RemoveAt(i);
                free.Push(voice);
            }
            Music.Tick(dt);
            Dialogue.Tick();
            if (Metering) UpdateMeters(dt);
        }

        public bool Paused => pausedNow;
        public void RequestPause(bool paused) { requestedPause = paused; UpdatePause(); }

        void UpdatePause()
        {
            bool paused = requestedPause || (Settings.pauseWithTimeScale && Time.timeScale == 0f);
            if (paused == pausedNow) return;
            pausedNow = paused;
            foreach (var v in Active)
                if (v.InUse && (!paused || PausesWithGame(v.Bus))) v.SetPaused(paused, true);
            if (!paused || PausesWithGame(Music.Bus)) Music.SetPaused(paused);
        }

        static bool PausesWithGame(AudioBus bus) => bus == null || bus.pausesWithGame;

        void UpdateOcclusion()
        {
            var ear = Listener;
            if (ear == null || Active.Count == 0) return;
            int checks = Settings.occlusionChecksPerFrame;
            for (int step = 0; step < Active.Count && checks > 0; step++)
            {
                var v = Active[++occlusionCursor % Active.Count];
                if (!v.InUse || !v.Sound.occlusion || v.Sound.space == SpaceMode.Flat) continue;
                checks--;
                v.Occluded = Occlusion.Blocked(v.Position, ear.position, v.Sound.space == SpaceMode.World3D, Settings.occluders);
            }
        }

        void UpdateMeters(float dt)
        {
            foreach (var b in Buses) b.peak = Mathf.Max(0f, b.peak - dt * 1.6f);
            foreach (var v in Active)
            {
                if (!v.InUse) continue;
                v.Peak = Mathf.Max(ReadPeak(v.Source), v.Peak - dt * 2f);
                AddPeak(v.Bus, v.Peak);
            }
            if (Music.IsPlaying) AddPeak(Music.Bus, Music.ReadPeak(ReadPeak));
        }

        float ReadPeak(AudioSource source)
        {
            source.GetOutputData(meterBuffer, 0);
            float peak = 0f;
            foreach (float s in meterBuffer) peak = Mathf.Max(peak, Mathf.Abs(s));
            return peak;
        }

        void AddPeak(AudioBus bus, float peak)
        {
            for (int depth = 0; bus != null && depth < 16; depth++, bus = bus.parent)
            {
                var state = GetBus(bus);
                state.peak = Mathf.Max(state.peak, peak);
            }
        }

        // ---------- Buses ----------

        public BusState GetBus(AudioBus bus)
        {
            if (busLookup.TryGetValue(bus, out var state)) return state;
            state = new BusState { bus = bus, volume = Mathf.Clamp01(PlayerPrefs.GetFloat(bus.SaveKey, 1f)) };
            busLookup.Add(bus, state);
            Buses.Add(state);
            if (bus.parent != null) GetBus(bus.parent);
            ComputeGain(state, 0);
            return state;
        }

        public void SetSolo(AudioBus bus, bool solo)
        {
            GetBus(bus).solo = solo;
            anySolo = false;
            foreach (var b in Buses) anySolo |= b.solo;
        }

        void UpdateBuses(float dt)
        {
            // Ducking first, because a bus gain below depends on it.
            for (int i = 0; i < Buses.Count; i++)
            {
                var state = Buses[i];
                var rules = state.bus.ducking;
                if (state.duckNow.Length != rules.Count) state.duckNow = new float[rules.Count];
                state.duckDb = 0f;
                for (int r = 0; r < rules.Count; r++)
                {
                    var rule = rules[r];
                    bool on = rule.whenPlaying != null && GetBus(rule.whenPlaying).voices > 0;
                    float target = on ? rule.amountDb : 0f;
                    float seconds = on ? rule.attack : rule.release;
                    float step = seconds <= 0f ? 100f : Mathf.Abs(rule.amountDb) / seconds * dt;
                    state.duckNow[r] = Mathf.MoveTowards(state.duckNow[r], target, step);
                    // The deepest rule wins. Adding them would make music vanish when two fire together.
                    state.duckDb = Mathf.Min(state.duckDb, state.duckNow[r]);
                }
                state.stateDb = StateChange(state.bus);
            }
            for (int i = 0; i < Buses.Count; i++) ComputeGain(Buses[i], 0);
        }

        float ComputeGain(BusState state, int depth)
        {
            if (state.frame == Time.frameCount) return state.gain;
            var bus = state.bus;
            float gain = state.muted ? 0f
                : state.volume * Decibels.ToLinear(bus.levelDb) * Decibels.ToLinear(state.duckDb) *
                  Decibels.ToLinear(state.stateDb);
            if (bus.parent != null && depth < 16) gain *= ComputeGain(GetBus(bus.parent), depth + 1);
            state.gain = gain;
            state.frame = Time.frameCount;
            return gain;
        }

        public float BusGain(AudioBus bus)
        {
            if (bus == null) return anySolo ? 0f : 1f;
            var state = GetBus(bus);
            if (anySolo && !SoloAllows(bus)) return 0f;
            return state.gain;
        }

        bool SoloAllows(AudioBus bus)
        {
            foreach (var b in Buses) if (b.solo && bus.IsInside(b.bus)) return true;
            return false;
        }

        /// <summary>Makes a player volume change count this frame.</summary>
        public void RefreshGains()
        {
            foreach (var b in Buses) b.frame = -1;
            foreach (var b in Buses) ComputeGain(b, 0);
        }

        // ---------- Mix states ----------

        public void PushState(MixState state)
        {
            foreach (var s in states)
                if (s.state == state)
                {
                    if (++s.holds == 1 && state.snapshot != null) state.snapshot.TransitionTo(state.fadeIn);
                    return;
                }
            states.Add(new ActiveState { state = state, holds = 1 });
            if (state.snapshot != null) state.snapshot.TransitionTo(state.fadeIn);
        }

        public void PopState(MixState state)
        {
            foreach (var s in states)
                if (s.state == state && s.holds > 0 && --s.holds == 0 && state.snapshotAfter != null)
                    state.snapshotAfter.TransitionTo(state.fadeOut);
        }

        public bool IsStateActive(MixState state)
        {
            foreach (var s in states) if (s.state == state) return s.holds > 0;
            return false;
        }

        void UpdateStates(float dt)
        {
            for (int i = states.Count - 1; i >= 0; i--)
            {
                var s = states[i];
                bool on = s.holds > 0;
                float seconds = on ? s.state.fadeIn : s.state.fadeOut;
                s.weight = Mathf.MoveTowards(s.weight, on ? 1f : 0f, seconds <= 0f ? 1f : dt / seconds);
                if (!on && s.weight <= 0f) states.RemoveAt(i);
            }
        }

        float StateChange(AudioBus bus)
        {
            float db = 0f;
            foreach (var s in states)
                foreach (var change in s.state.changes)
                    if (change.bus == bus) db += change.changeDb * s.weight;
            return Mathf.Max(Decibels.Silence, db);
        }

        // ---------- Parameters, listener, events ----------

        public float GetParameter(AudioParameter p) => parameters.TryGetValue(p, out float v) ? v : p.defaultValue;
        public void SetParameter(AudioParameter p, float value) => parameters[p] = Mathf.Clamp(value, p.min, p.max);

        public EventState GetEvent(SoundEvent sound)
        {
            if (!Events.TryGetValue(sound, out var state)) Events.Add(sound, state = new EventState());
            return state;
        }

        public Transform Listener
        {
            get
            {
                if (listener != null) return listener;
                double now = Time.unscaledTimeAsDouble;
                if (now < nextListenerSearch) return null;
                // Only while no listener is known, and at most once a second. Add AudioCenterListener to avoid it.
                nextListenerSearch = now + 1.0;
                var found = FindAnyObjectByType<AudioListener>();
                return listener = found != null ? found.transform : null;
            }
            set { listener = value; nextListenerSearch = 0; }
        }

        void OnDestroy()
        {
            foreach (var v in Active) v.End();
            Active.Clear();
            GameAudio.RunnerDestroyed(this);
        }
    }
}
