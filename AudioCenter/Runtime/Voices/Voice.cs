using UnityEngine;

namespace AudioCenter
{
    /// <summary>One AudioSource and everything needed to play, shape and recycle it.</summary>
    internal sealed class Voice
    {
        const int MaxOverrides = 8;
        const float OpenLowPass = 22000f;

        public readonly AudioSource Source;
        readonly GameObject host;
        readonly Transform transform;
        AudioLowPassFilter lowPass;

        public uint Generation { get; private set; }
        public bool InUse { get; private set; }
        public bool Stopping { get; private set; }
        public bool Paused => pausedByUser || pausedByGame;
        public SoundEvent Sound { get; private set; }
        public AudioBus Bus { get; private set; }
        public AudioClip Clip { get; private set; }
        public double StartedAt { get; private set; }
        public float Distance { get; private set; }
        /// <summary>Level after everything except Unity's own 3D distance curve.</summary>
        public float Gain { get; private set; }
        /// <summary>Estimated level at the listener, used to find the quietest voice.</summary>
        public float Audibility { get; private set; }
        public float Peak;
        public bool Occluded;
        public float UserGain = 1f;
        public float UserPitch = 1f;

        Transform follow;
        bool hadFollow, pausedByUser, pausedByGame, needsLowPass;
        float baseGain, basePitch, fade, fadeTarget, fadeRate, occlusion;
        double startDsp;

        // Parameter overrides and smoothed values. Fixed size, so playing a sound allocates nothing.
        readonly AudioParameter[] overrideKeys = new AudioParameter[MaxOverrides];
        readonly float[] overrideValues = new float[MaxOverrides];
        int overrideCount;
        float[] smoothed = new float[4];

        public Voice(Transform parent, int number)
        {
            host = new GameObject("Voice " + number);
            transform = host.transform;
            transform.SetParent(parent, false);
            Source = host.AddComponent<AudioSource>();
            Source.playOnAwake = false;
            host.SetActive(false);
        }

        public bool IsAlive => host != null;
        public Vector3 Position => transform.position;

        /// <summary>Sets every property, so nothing can leak in from the sound that used this voice before.</summary>
        public void Begin(SoundEvent sound, AudioBus bus, ClipEntry entry, in PlayOptions options,
            Transform listener, float volumeDb, float semitones, float delay)
        {
            Generation++;
            InUse = true;
            Stopping = pausedByUser = pausedByGame = Occluded = false;
            Sound = sound;
            Bus = bus;
            Clip = entry?.clip;
            follow = options.follow;
            hadFollow = follow != null;
            StartedAt = Time.unscaledTimeAsDouble;
            UserGain = Mathf.Clamp01(options.volume);
            UserPitch = 1f;
            baseGain = Decibels.ToLinear(volumeDb);
            basePitch = Decibels.SemitonesToPitch(semitones + options.semitones);
            overrideCount = 0;
            occlusion = 0f;
            Peak = 0f;
            fade = sound.fadeIn > 0f ? 0f : 1f;
            fadeTarget = 1f;
            fadeRate = sound.fadeIn > 0f ? 1f / sound.fadeIn : 0f;

            host.SetActive(true);
            transform.position = options.position;

            if (sound.container != null) Source.resource = sound.container;
            else Source.clip = Clip;
            // A container has its own loop setting.
            Source.loop = sound.loop && sound.container == null;
            Source.priority = (int)sound.priority;
            Source.outputAudioMixerGroup = bus != null ? bus.ResolveMixerGroup() : null;
            Source.mute = false;
            Source.bypassEffects = Source.bypassListenerEffects = Source.bypassReverbZones = false;
            Source.panStereo = 0f;
            Source.dopplerLevel = sound.space == SpaceMode.World3D ? sound.doppler : 0f;
            Source.spread = sound.spread;
            Source.reverbZoneMix = sound.space == SpaceMode.World3D ? sound.reverbZoneMix : 0f;
            Source.rolloffMode = AudioRolloffMode.Custom;
            Source.maxDistance = sound.maxDistance;
            Source.minDistance = sound.minDistance;
            if (sound.space == SpaceMode.World3D)
                Source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, sound.Rolloff);

            PrepareParameters();
            PrepareLowPass();
            Tick(0f, listener, true);

            double now = AudioSettings.dspTime;
            startDsp = options.startDspTime > now ? options.startDspTime : now + delay;
            if (startDsp > now) Source.PlayScheduled(startDsp);
            else Source.Play();
        }

        void PrepareParameters()
        {
            int count = Sound.parameters.Count;
            if (smoothed.Length < count) smoothed = new float[count];
            for (int i = 0; i < count; i++)
                if (Sound.parameters[i].parameter != null) smoothed[i] = TargetValue(Sound.parameters[i].parameter);
        }

        void PrepareLowPass()
        {
            needsLowPass = Sound.occlusion && Sound.space != SpaceMode.Flat;
            foreach (var p in Sound.parameters)
                if (p.parameter != null && p.target == ParameterTarget.LowPassHz) needsLowPass = true;
#if UNITY_WEBGL && !UNITY_EDITOR
            needsLowPass = false; // Unity's Web audio has no filters. Volume changes still apply.
#endif
            if (needsLowPass && lowPass == null) lowPass = host.AddComponent<AudioLowPassFilter>();
            if (lowPass == null) return;
            lowPass.enabled = needsLowPass;
            lowPass.cutoffFrequency = OpenLowPass;
        }

        float TargetValue(AudioParameter parameter)
        {
            for (int i = 0; i < overrideCount; i++)
                if (overrideKeys[i] == parameter) return overrideValues[i];
            return GameAudio.GetParameter(parameter);
        }

        public void SetParameter(AudioParameter parameter, float value)
        {
            if (parameter == null) return;
            value = Mathf.Clamp(value, parameter.min, parameter.max);
            for (int i = 0; i < overrideCount; i++)
                if (overrideKeys[i] == parameter) { overrideValues[i] = value; return; }
            if (overrideCount == MaxOverrides) return;
            overrideKeys[overrideCount] = parameter;
            overrideValues[overrideCount++] = value;
        }

        public void MoveTo(Vector3 position)
        {
            follow = null;
            hadFollow = false;
            transform.position = position;
        }

        public void FollowTarget(Transform target)
        {
            follow = target;
            hadFollow = target != null;
        }

        public void Stop(float seconds)
        {
            if (!InUse) return;
            if (seconds < 0f) seconds = Sound.fadeOut;
            bool started = AudioSettings.dspTime >= startDsp;
            if (seconds <= 0f || Paused || !started) { End(); return; }
            float rate = 1f / seconds;
            if (Stopping && rate <= fadeRate) return; // Already stopping faster.
            Stopping = true;
            fadeTarget = 0f;
            fadeRate = rate;
        }

        public void SetPaused(bool paused, bool byGame)
        {
            bool before = Paused;
            if (byGame) pausedByGame = paused; else pausedByUser = paused;
            if (before == Paused) return;
            if (Paused) Source.Pause(); else Source.UnPause();
        }

        /// <returns>False when the sound is over and the voice can be reused.</returns>
        public bool Tick(float dt, Transform listener, bool starting = false)
        {
            if (!InUse) return false;
            if (!starting)
            {
                if (Paused) return true;
#if UNITY_EDITOR
                // The Editor's Pause button makes every source report that it stopped. They all come back on resume.
                if (UnityEditor.EditorApplication.isPaused) return true;
#endif
                if (hadFollow && follow == null)
                {
                    // The followed object was destroyed. One-shots finish where they are; loops must not live on.
                    hadFollow = false;
                    if ((Sound.loop || Sound.container != null) && !Stopping) Stop(-1f);
                    if (!InUse) return false;
                }
                bool waiting = AudioSettings.dspTime < startDsp + 0.05;
                if (!waiting && !Source.isPlaying && !AudioListener.pause) { End(); return false; }
            }
            if (follow != null) transform.position = follow.position;

            if (fade != fadeTarget)
            {
                fade = Mathf.MoveTowards(fade, fadeTarget, fadeRate * dt);
                if (Stopping && fade <= 0f) { End(); return false; }
            }

            float gain = baseGain * UserGain * fade * GameAudio.BusGain(Bus);
            float pitch = basePitch * UserPitch;
            float cutoff = OpenLowPass;
            ApplyParameters(dt, ref gain, ref pitch, ref cutoff);
            ApplyOcclusion(dt, ref gain, ref cutoff);
            if (Sound.followTimeScale) pitch *= Mathf.Max(0.01f, Time.timeScale);

            ApplySpace(listener, ref gain, out float distanceGain);
            Gain = Mathf.Clamp01(gain);
            Audibility = Gain * distanceGain;
            Source.volume = Gain;
            Source.pitch = pitch;
            if (needsLowPass) lowPass.cutoffFrequency = cutoff;
            return true;
        }

        void ApplyParameters(float dt, ref float gain, ref float pitch, ref float cutoff)
        {
            var bindings = Sound.parameters;
            int count = Mathf.Min(bindings.Count, smoothed.Length); // A binding can be added in Play mode.
            for (int i = 0; i < count; i++)
            {
                var parameter = bindings[i].parameter;
                if (parameter == null) continue;
                float target = TargetValue(parameter);
                smoothed[i] = parameter.smoothing <= 0f
                    ? target
                    : Mathf.MoveTowards(smoothed[i], target, (parameter.max - parameter.min) / parameter.smoothing * dt);
                float y = bindings[i].curve.Evaluate(parameter.Normalize(smoothed[i]));
                switch (bindings[i].target)
                {
                    case ParameterTarget.VolumeDb: gain *= Decibels.ToLinear(Mathf.Min(0f, y)); break;
                    case ParameterTarget.PitchSemitones: pitch *= Decibels.SemitonesToPitch(y); break;
                    case ParameterTarget.LowPassHz: cutoff = Mathf.Min(cutoff, Mathf.Clamp(y, 10f, OpenLowPass)); break;
                }
            }
        }

        void ApplyOcclusion(float dt, ref float gain, ref float cutoff)
        {
            if (!Sound.occlusion || Sound.space == SpaceMode.Flat) return;
            occlusion = Mathf.MoveTowards(occlusion, Occluded ? 1f : 0f, dt * 5f);
            if (occlusion <= 0f) return;
            GameAudio.OcclusionSettings(out float db, out float hz);
            gain *= Decibels.ToLinear(db * occlusion);
            // Blended by ratio, because hearing follows octaves and not hertz.
            cutoff = Mathf.Min(cutoff, OpenLowPass * Mathf.Pow(hz / OpenLowPass, occlusion));
        }

        void ApplySpace(Transform listener, ref float gain, out float distanceGain)
        {
            distanceGain = 1f;
            Distance = 0f;
            Source.panStereo = 0f;
            if (Sound.space == SpaceMode.Flat || listener == null) { Source.spatialBlend = 0f; return; }

            Vector3 offset = transform.position - listener.position;
            if (Sound.space == SpaceMode.World2D) offset.z = 0f;
            Distance = offset.magnitude;
            float level = Attenuation.Evaluate(Sound.falloff, Sound.minDistance, Sound.maxDistance, Distance);

            if (Sound.space == SpaceMode.World3D && !GameAudio.CenterPanning)
            {
                Source.spatialBlend = 1f; // Unity applies the same curve itself.
                distanceGain = level;
                return;
            }
            Source.spatialBlend = 0f;
            gain *= level;
            if (Sound.space == SpaceMode.World2D && !GameAudio.CenterPanning)
                Source.panStereo = Mathf.Clamp(offset.x / Sound.maxDistance, -1f, 1f) * 0.9f;
        }

        public void End()
        {
            if (!InUse) return;
            InUse = false;
            if (host == null) return; // The scene or game is shutting down.
            Source.Stop();
            Source.clip = null;
            host.SetActive(false);
            follow = null;
            for (int i = 0; i < overrideCount; i++) overrideKeys[i] = null;
        }
    }
}
