using UnityEngine;

namespace AudioCenter
{
    /// <summary>One AudioSource and everything needed to play, shape and recycle it.</summary>
    internal sealed class Voice
    {
        const int MaxOverrides = 8;
        const float OpenLowPass = 22000f;
        const float ReturnFade = 0.2f;

        public readonly AudioSource Source;
        readonly GameObject host;
        readonly Transform transform;
        AudioLowPassFilter lowPass;

        public uint Generation { get; private set; }
        public bool InUse { get; private set; }
        public bool Stopping { get; private set; }
        /// <summary>A loop without a free voice: silent, but it keeps its place and its settings, and comes back.</summary>
        public bool Waiting { get; private set; }
        /// <summary>Fading out for a moment before it waits.</summary>
        public bool Leaving => Stopping && thenWait;
        /// <summary>The object this sound is on, or null.</summary>
        public Transform Target => follow;
        public double WaitingSince { get; private set; }
        /// <summary>False until a loop that began by waiting gets a voice.</summary>
        public bool Heard { get; private set; }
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
        /// <summary>The level it would have with a voice, without fades.</summary>
        public float Wanted { get; private set; }
        public float Peak;
        public bool Occluded;
        public float UserGain = 1f;
        public float UserPitch = 1f;

        Transform follow;
        bool hadFollow, pausedByUser, pausedByGame, needsLowPass;
        float baseGain, basePitch, fade, fadeTarget, fadeRate, occlusion;
        double startDsp, startLeft;

        // A layered or repeated sound uses several voices. The first one leads: the handle, the limits and
        // the voice count see only that one, and it stays in use until every part has ended.
        readonly Voice[] parts = new Voice[SoundRoller.MaxParts - 1];
        int partCount;
        bool finished, thenWait;
        int silentFrames, restarts;
        double waitDelay, waitTime; // Where a waiting loop is: seconds until it starts, then seconds into the clip.
        public Voice Lead { get; private set; }

        SoundLayer layer;
        float layerValue, pan, baseLowPassHz, driftTime, driftOffset;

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
        /// <param name="startAt">Exact start on the audio clock. 0 starts now.</param>
        /// <param name="wait">Begin silent, because no voice is free.</param>
        public void Begin(SoundEvent sound, AudioBus bus, in PartPlan part, in PlayOptions options,
            Transform listener, double startAt, Voice lead, bool wait)
        {
            Generation++;
            InUse = true;
            overrideCount = 0;
            Stopping = thenWait = pausedByUser = pausedByGame = Occluded = false;
            Waiting = wait;
            Heard = !wait;
            waitDelay = waitTime = 0.0;
            silentFrames = restarts = 0;
            Sound = sound;
            Bus = bus;
            Clip = part.entry?.clip;
            Lead = lead;
            partCount = 0;
            finished = false;
            if (lead != null) lead.parts[lead.partCount++] = this;
            layer = part.layer;
            layerValue = layer != null && layer.parameter != null ? TargetValue(layer.parameter) : 0f;
            pan = part.pan;
            baseLowPassHz = part.lowPassHz;
            driftTime = 0f;
            driftOffset = Random.value;
            follow = options.follow;
            hadFollow = follow != null;
            StartedAt = Time.unscaledTimeAsDouble;
            UserGain = Mathf.Clamp01(options.volume);
            UserPitch = 1f;
            baseGain = Decibels.ToLinear(part.db);
            basePitch = Decibels.SemitonesToPitch(part.semitones + options.semitones);
            occlusion = 0f;
            Peak = 0f;
            fade = sound.fadeIn > 0f ? 0f : 1f;
            fadeTarget = 1f;
            fadeRate = sound.fadeIn > 0f ? 1f / sound.fadeIn : 0f;

            host.SetActive(true);
            transform.position = options.position;

            bool container = Clip == null;
            if (container) Source.resource = sound.container;
            else Source.clip = Clip;
            // A container has its own loop setting.
            Source.loop = sound.loop && !container && (layer == null || layer.loop);
            Source.priority = (int)sound.priority;
            Source.outputAudioMixerGroup = bus != null ? bus.ResolveMixerGroup() : null;
            Source.mute = false;
            Source.bypassEffects = Source.bypassListenerEffects = Source.bypassReverbZones = false;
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

            if (!container && part.start > 0f) Source.timeSamples = Mathf.Min((int)(part.start * Clip.samples), Clip.samples - 1);
            startLeft = 0.0;
            startDsp = startAt > 0.0 ? startAt : AudioSettings.dspTime;
            if (wait) { Rest(); return; }
            if (startAt > AudioSettings.dspTime) Source.PlayScheduled(startAt);
            else Source.Play();
        }

        // ---------- Waiting for a voice ----------

        bool Loops => Source.loop || Clip == null && Sound.loop;

        /// <summary>True for a loop, which can come back later. A one-shot that loses its voice is over.</summary>
        public bool CanWait
        {
            get
            {
                if (!Sound.loop || Stopping) return false;
                if (Loops && !finished) return true;
                for (int i = 0; i < partCount; i++) if (Owns(i) && parts[i].Loops) return true;
                return false;
            }
        }

        /// <summary>Gives the voice up with a short fade. The handle stays valid, and Return brings the sound back.</summary>
        public void Leave(float seconds)
        {
            if (!InUse || Stopping || Waiting) return;
            for (int i = 0; i < partCount; i++)
            {
                if (!Owns(i)) continue;
                // A start noise on top of a loop has had its moment.
                if (parts[i].Loops) parts[i].Leave(seconds); else parts[i].Stop(seconds);
            }
            if (Lead == null && !Loops) finished = true;
            if (Paused || finished || AudioSettings.dspTime < startDsp) { Rest(); return; }
            Stopping = thenWait = true;
            fadeTarget = 0f;
            fadeRate = 1f / seconds;
        }

        void Rest()
        {
            double now = AudioSettings.dspTime;
            waitDelay = startLeft > 0.0 ? startLeft : startDsp > now ? startDsp - now : 0.0;
            waitTime = Clip != null ? (double)Source.timeSamples / Clip.frequency : 0.0;
            startLeft = 0.0;
            Waiting = true;
            WaitingSince = Time.unscaledTimeAsDouble;
            Stopping = thenWait = false;
            Gain = Audibility = 0f;
            Source.Stop();
            host.SetActive(false);
        }

        /// <summary>Takes a voice again, at the place the loop would have reached by now.</summary>
        public void Return()
        {
            if (!Waiting) return;
            Waiting = false;
            fade = 0f;
            fadeTarget = 1f;
            fadeRate = 1f / (Heard ? ReturnFade : Mathf.Max(ReturnFade, Sound.fadeIn));
            Heard = true;
            StartedAt = Time.unscaledTimeAsDouble;
            host.SetActive(true);
            startDsp = AudioSettings.dspTime + waitDelay;
            if (finished) return;
            Source.volume = 0f;
            if (Clip != null) Source.timeSamples = (int)(waitTime * Clip.frequency) % Clip.samples;
            if (waitDelay > 0.0) Source.PlayScheduled(startDsp); else Source.Play();
        }

        /// <summary>
        /// A loop never ends by itself. If it went silent, its file was replaced by a send from REAPER, or the player
        /// changed to other headphones, so it starts again.
        /// </summary>
        bool Restart()
        {
            if (finished || !Source.loop || Clip == null || Clip.loadState == AudioDataLoadState.Failed || restarts >= 5) return false;
            if (++silentFrames < 3) return true;
            silentFrames = -20;
            restarts++;
            Source.Play();
            return true;
        }

        void AdvanceWait(float dt)
        {
            if (waitDelay > 0.0) { waitDelay = System.Math.Max(0.0, waitDelay - dt); return; }
            if (Clip != null) waitTime = (waitTime + dt * Source.pitch) % Clip.length;
        }

        /// <summary>The loudest that this voice and its parts want to be.</summary>
        public float GroupWanted
        {
            get
            {
                float loudest = finished ? 0f : Wanted;
                for (int i = 0; i < partCount; i++) if (Owns(i)) loudest = Mathf.Max(loudest, parts[i].Wanted);
                return loudest;
            }
        }

        /// <summary>The loudest of this voice and its parts.</summary>
        public float GroupAudibility
        {
            get
            {
                float loudest = Audibility;
                for (int i = 0; i < partCount; i++) if (Owns(i)) loudest = Mathf.Max(loudest, parts[i].Audibility);
                return loudest;
            }
        }

        bool AnyPartInUse
        {
            get
            {
                for (int i = 0; i < partCount; i++) if (Owns(i)) return true;
                return false;
            }
        }

        // A part that ended may already play something else for another sound.
        bool Owns(int i) => parts[i].InUse && parts[i].Lead == this;

        public void SetUserGain(float gain)
        {
            UserGain = gain;
            for (int i = 0; i < partCount; i++) if (Owns(i)) parts[i].UserGain = gain;
        }

        public void SetUserPitch(float pitch)
        {
            UserPitch = pitch;
            for (int i = 0; i < partCount; i++) if (Owns(i)) parts[i].UserPitch = pitch;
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
            needsLowPass = Sound.space != SpaceMode.Flat && (Sound.occlusion || Sound.farLowPassHz < OpenLowPass - 1f) ||
                           baseLowPassHz < OpenLowPass - 1f || Sound.drift.lowPassHz < OpenLowPass - 1f;
            foreach (var p in Sound.parameters)
                if (p.parameter != null && p.target == ParameterTarget.LowPassHz) needsLowPass = true;
#if UNITY_WEBGL && !UNITY_EDITOR
            needsLowPass = false; // Unity's Web audio has no filters. Volume changes still apply.
#endif
            if (needsLowPass && lowPass == null) lowPass = host.AddComponent<AudioLowPassFilter>();
            if (lowPass == null) return;
            lowPass.enabled = needsLowPass;
            lowPass.cutoffFrequency = baseLowPassHz;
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
            for (int i = 0; i < partCount; i++) if (Owns(i)) parts[i].SetParameter(parameter, value);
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
            for (int i = 0; i < partCount; i++) if (Owns(i)) parts[i].MoveTo(position);
        }

        public void FollowTarget(Transform target)
        {
            follow = target;
            hadFollow = target != null;
            for (int i = 0; i < partCount; i++) if (Owns(i)) parts[i].FollowTarget(target);
        }

        public void Stop(float seconds)
        {
            if (!InUse) return;
            thenWait = false;
            if (seconds < 0f) seconds = Sound.fadeOut;
            for (int i = 0; i < partCount; i++) if (Owns(i)) parts[i].Stop(seconds);
            bool started = AudioSettings.dspTime >= startDsp;
            if (seconds <= 0f || Paused || Waiting) { End(); return; }
            if (!started || finished)
            {
                // Nothing to fade here, but the other parts may still be fading.
                if (!AnyPartInUse) { End(); return; }
                Source.Stop();
                finished = Stopping = true;
                return;
            }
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
            // The runner pauses every voice with the game. A handle only knows the lead.
            if (!byGame) for (int i = 0; i < partCount; i++) if (Owns(i)) parts[i].SetPaused(paused, false);
            if (before == Paused || finished || Waiting) return;
            double now = AudioSettings.dspTime;
            if (Paused)
            {
                // The audio clock does not stop, so a sound that has not started yet would start during the pause.
                startLeft = startDsp > now ? startDsp - now : 0.0;
                if (startLeft > 0.0) Source.Stop(); else Source.Pause();
            }
            else if (startLeft > 0.0)
            {
                startDsp = now + startLeft;
                startLeft = 0.0;
                Source.PlayScheduled(startDsp);
            }
            else Source.UnPause();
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
                bool soon = AudioSettings.dspTime < startDsp + 0.05;
                if (Waiting || soon || AudioListener.pause) silentFrames = 0;
                else if (Source.isPlaying) silentFrames = restarts = 0;
                else if (!Restart()) finished = true;
                if (finished)
                {
                    if (!AnyPartInUse) { End(); return false; }
                    Gain = Audibility = Wanted = 0f;
                    return true;
                }
                if (Waiting) AdvanceWait(dt);
            }
            if (follow != null) transform.position = follow.position;

            if (fade != fadeTarget)
            {
                fade = Mathf.MoveTowards(fade, fadeTarget, fadeRate * dt);
                if (Stopping && fade <= 0f)
                {
                    if (!thenWait) { End(); return false; }
                    Rest();
                }
            }

            float gain = baseGain * UserGain * GameAudio.BusGain(Bus);
            float pitch = basePitch * UserPitch;
            float cutoff = baseLowPassHz;
            ApplyLayer(dt, ref gain);
            ApplyDrift(dt, ref gain, ref pitch, ref cutoff);
            ApplyParameters(dt, ref gain, ref pitch, ref cutoff);
            ApplyOcclusion(dt, ref gain, ref cutoff);
            if (Sound.followTimeScale) pitch *= Mathf.Max(0.01f, Time.timeScale);

            ApplySpace(listener, ref gain, ref cutoff, out float distanceGain);
            Wanted = Mathf.Clamp01(gain) * distanceGain;
            Gain = Waiting ? 0f : Mathf.Clamp01(gain * fade);
            Audibility = Gain * distanceGain;
            Source.volume = Gain;
            Source.pitch = pitch;
            if (needsLowPass) lowPass.cutoffFrequency = cutoff;
            return true;
        }

        void ApplyLayer(float dt, ref float gain)
        {
            if (layer == null || layer.parameter == null) return;
            layerValue = layer.parameter.Smooth(layerValue, TargetValue(layer.parameter), dt);
            gain *= Mathf.Clamp01(layer.blend.Evaluate(layer.parameter.Normalize(layerValue)));
        }

        void ApplyDrift(float dt, ref float gain, ref float pitch, ref float cutoff)
        {
            var drift = Sound.drift;
            if (!drift.IsOn) return;
            driftTime += dt;
            float x = drift.Evaluate(driftTime, driftOffset);
            if (drift.volumeDb > 0f) gain *= Decibels.ToLinear(-drift.volumeDb * x);
            if (drift.semitones > 0f) pitch *= Decibels.SemitonesToPitch(drift.semitones * (x * 2f - 1f));
            if (drift.lowPassHz < OpenLowPass) cutoff = Mathf.Min(cutoff, Dice.BlendHz(OpenLowPass, drift.lowPassHz, x));
        }

        void ApplyParameters(float dt, ref float gain, ref float pitch, ref float cutoff)
        {
            var bindings = Sound.parameters;
            int count = Mathf.Min(bindings.Count, smoothed.Length); // A binding can be added in Play mode.
            for (int i = 0; i < count; i++)
            {
                var parameter = bindings[i].parameter;
                if (parameter == null) continue;
                smoothed[i] = parameter.Smooth(smoothed[i], TargetValue(parameter), dt);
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
            cutoff = Mathf.Min(cutoff, Dice.BlendHz(OpenLowPass, hz, occlusion));
        }

        void ApplySpace(Transform listener, ref float gain, ref float cutoff, out float distanceGain)
        {
            distanceGain = 1f;
            Distance = 0f;
            float side = GameAudio.CenterPanning || Sound.space == SpaceMode.World3D ? 0f : pan;
            Source.panStereo = side;
            if (Sound.space == SpaceMode.Flat || listener == null) { Source.spatialBlend = 0f; return; }

            Vector3 offset = transform.position - listener.position;
            if (Sound.space == SpaceMode.World2D) offset.z = 0f;
            Distance = offset.magnitude;
            float level = Attenuation.Evaluate(Sound.falloff, Sound.minDistance, Sound.maxDistance, Distance);

            if (Sound.farLowPassHz < OpenLowPass)
                cutoff = Mathf.Min(cutoff, Dice.BlendHz(OpenLowPass, Sound.farLowPassHz,
                    Mathf.InverseLerp(Sound.minDistance, Sound.maxDistance, Distance)));

            if (Sound.space == SpaceMode.World3D && !GameAudio.CenterPanning)
            {
                Source.spatialBlend = 1f; // Unity applies the same curve itself.
                distanceGain = level;
                return;
            }
            Source.spatialBlend = 0f;
            gain *= level;
            if (Sound.space == SpaceMode.World2D && !GameAudio.CenterPanning)
                Source.panStereo = Mathf.Clamp(Mathf.Clamp(offset.x / Sound.maxDistance, -1f, 1f) * 0.9f + side, -1f, 1f);
        }

        public void End()
        {
            if (!InUse) return;
            InUse = Waiting = thenWait = false;
            for (int i = 0; i < partCount; i++)
            {
                if (Owns(i)) parts[i].End();
                parts[i] = null;
            }
            partCount = 0;
            Lead = null;
            layer = null;
            if (host == null) return; // The scene or game is shutting down.
            Source.Stop();
            Source.clip = null;
            host.SetActive(false);
            follow = null;
            for (int i = 0; i < overrideCount; i++) overrideKeys[i] = null;
        }
    }
}
