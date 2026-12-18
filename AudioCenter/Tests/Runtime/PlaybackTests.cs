using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace AudioCenter.Tests
{
    public class PlaybackTests
    {
        GameObject ear;

        [SetUp] public void SetUp()
        {
            ear = new GameObject("Ear", typeof(AudioListener));
            GameAudio.Listener = ear.transform;
        }

        [TearDown] public void TearDown()
        {
            Time.timeScale = 1f;
            GameAudio.Paused = false;
            GameAudio.Music.Stop(0f);
            Object.DestroyImmediate(ear);
            if (GameAudio.RunnerOrNull != null) Object.DestroyImmediate(GameAudio.RunnerOrNull.gameObject);
        }

        static AudioClip Tone(float seconds)
        {
            int n = (int)(seconds * 44100);
            var clip = AudioClip.Create("tone", n, 1, 44100, false);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Sin(i * 0.06f) * 0.2f;
            clip.SetData(data, 0);
            return clip;
        }

        static SoundEvent Sound(float seconds = 1f)
        {
            var s = ScriptableObject.CreateInstance<SoundEvent>();
            s.name = "test";
            s.clips.Add(new ClipEntry { clip = Tone(seconds) });
            s.cooldown = 0f;
            s.volumeDb = s.pitch = Vector2.zero;
            return s;
        }

        static AudioBus Bus(string name)
        {
            var b = ScriptableObject.CreateInstance<AudioBus>();
            b.name = name;
            b.saveKey = "test." + name;
            PlayerPrefs.DeleteKey(b.SaveKey);
            return b;
        }

        static MusicTrack Track(float seconds, float bpm)
        {
            var t = ScriptableObject.CreateInstance<MusicTrack>();
            t.bpm = bpm;
            t.layers.Add(new MusicLayer { clip = Tone(seconds) });
            t.layers.Add(new MusicLayer { clip = Tone(seconds), intensity = AnimationCurve.Linear(0, 0, 1, 1) });
            t.layerFade = 0f;
            return t;
        }

        static Voice Voice(SoundHandle h) => h.Voice;

        [UnityTest] public IEnumerator OneShotEndsAndReturnsItsVoice()
        {
            var h = Sound(0.15f).Play();
            Assert.IsTrue(h.IsPlaying);
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.IsFalse(h.IsPlaying);
            Assert.AreEqual(0, GameAudio.RunnerOrNull.Active.Count);
        }

        [UnityTest] public IEnumerator OldHandleCannotTouchANewSound()
        {
            var s = Sound();
            var old = s.Play();
            var voice = Voice(old);
            old.Stop(0f);
            yield return null;
            yield return null;
            SoundHandle reused = default;
            for (int i = 0; i < 40 && !ReferenceEquals(Voice(reused), voice); i++) reused = s.Play();
            Assert.AreSame(voice, Voice(reused), "the test needs the same voice back");
            old.Stop(0f);
            old.SetVolume(0f);
            Assert.IsTrue(reused.IsPlaying);
            Assert.AreEqual(1f, voice.UserGain);
        }

        [UnityTest] public IEnumerator LimitsAreKept([Values] LimitAction rule)
        {
            var s = Sound();
            s.maxInstances = 3;
            s.whenFull = rule;
            var first = s.Play();
            for (int i = 0; i < 9; i++) s.Play();
            Assert.AreEqual(3, GameAudio.CountPlaying(s));
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.AreEqual(3, GameAudio.CountPlaying(s));
            if (rule == LimitAction.RejectNew) Assert.IsTrue(first.IsPlaying);
            if (rule == LimitAction.StealOldest) Assert.IsFalse(first.IsPlaying);
        }

        [Test] public void ImportantSoundsAreNotStolen()
        {
            var vital = Sound(); vital.priority = SoundPriority.Critical; vital.maxInstances = 0;
            var chatter = Sound(); chatter.priority = SoundPriority.Low; chatter.maxInstances = 0;
            int max = GameAudioMax();
            var handles = new SoundHandle[max];
            for (int i = 0; i < max; i++) handles[i] = vital.Play();
            Assert.IsFalse(chatter.Play().IsPlaying);
            foreach (var h in handles) Assert.IsTrue(h.IsPlaying);
        }

        static SoundEvent Loop(SoundPriority priority = SoundPriority.Normal)
        {
            var s = Sound(2f);
            s.loop = true;
            s.maxInstances = 0;
            s.priority = priority;
            return s;
        }

        [UnityTest] public IEnumerator LoopComesBackAfterABusyMoment()
        {
            int max = GameAudioMax();
            var loop = Loop();
            loop.volumeDb = new Vector2(-20f, -20f);
            var h = loop.Play();
            yield return new WaitForSecondsRealtime(0.2f);
            var shot = Sound(0.6f); shot.maxInstances = 0;
            for (int i = 0; i < max; i++) shot.Play();
            yield return new WaitForSecondsRealtime(0.15f);
            Assert.IsTrue(h.IsWaiting);
            Assert.IsTrue(h.IsPlaying, "The handle must stay usable");
            Assert.AreEqual(0, GameAudio.CountPlaying(loop));
            h.SetVolume(0.5f);
            yield return new WaitForSecondsRealtime(1.1f);
            Assert.IsFalse(h.IsWaiting);
            var v = Voice(h);
            Assert.IsTrue(v.Source.isPlaying);
            Assert.AreEqual(0.05f, v.Gain, 0.002f);
            // It kept moving in silence: 1.45 s into a 2 s clip, and not near the place where it was cut.
            Assert.That(v.Source.time, Is.InRange(1.0f, 1.95f));
            h.Stop(0f);
            Assert.IsFalse(h.IsPlaying);
        }

        [UnityTest] public IEnumerator LoopWithNoFreeVoiceStartsLater()
        {
            int max = GameAudioMax();
            var vital = Sound(5f); vital.priority = SoundPriority.Critical; vital.maxInstances = 0;
            var handles = new SoundHandle[max];
            for (int i = 0; i < max; i++) handles[i] = vital.Play();
            var loop = Loop(); loop.randomStart = 1f;
            var h = loop.Play();
            var stopped = loop.Play();
            Assert.IsTrue(h.IsWaiting);
            stopped.Stop();
            Assert.IsFalse(stopped.IsPlaying, "A waiting loop can be stopped");
            handles[0].Stop(0f);
            yield return null; yield return null; yield return null;
            Assert.IsFalse(h.IsWaiting);
            Assert.IsTrue(Voice(h).Source.isPlaying);
            Assert.AreEqual(1, GameAudio.CountPlaying(loop));
        }

        [UnityTest] public IEnumerator NearestLoopsAreHeardAndDoNotFlicker()
        {
            var torch = Loop(); torch.maxInstances = 3; torch.space = SpaceMode.World3D;
            torch.minDistance = 1f; torch.maxDistance = 100f; torch.cooldown = 0.03f;
            var torches = new GameObject[8];
            for (int i = 0; i < torches.Length; i++)
            {
                torches[i] = new GameObject("torch");
                torches[i].transform.position = new Vector3(i * 8f, 0f, 2f);
                torches[i].AddComponent<SoundEmitter>().Sound = torch;
            }
            yield return new WaitForSecondsRealtime(2f);
            var heard = new SoundHandle[8];
            for (int i = 0; i < 8; i++)
            {
                heard[i] = torches[i].GetComponent<SoundEmitter>().Handle;
                Assert.IsTrue(heard[i].IsPlaying);
                Assert.AreEqual(i > 2, heard[i].IsWaiting, "torch " + i);
            }
            double since = Voice(heard[0]).StartedAt;
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.AreEqual(since, Voice(heard[0]).StartedAt);
            Assert.AreEqual(3, GameAudio.CountPlaying(torch));

            ear.transform.position = new Vector3(56f, 0f, 0f);
            yield return new WaitForSecondsRealtime(1.5f);
            for (int i = 0; i < 8; i++) Assert.AreEqual(i < 5, heard[i].IsWaiting, "after walking, torch " + i);

            Object.Destroy(torches[0]);
            yield return null; yield return null;
            Assert.IsFalse(heard[0].IsPlaying, "A waiting loop ends with its object");
            foreach (var t in torches) Object.Destroy(t);
        }

        [UnityTest] public IEnumerator ReplacedLoopStaysGone()
        {
            var s = Loop(); s.maxInstances = 1; s.fadeOut = 0f;
            var old = s.Play();
            var next = s.Play();
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.IsFalse(old.IsPlaying);
            next.Stop();
            old = s.PlayAttached(ear.transform);
            next = s.PlayAttached(ear.transform);
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.IsFalse(old.IsPlaying, "Played again on the same object, so it was replaced");
            Assert.IsTrue(next.IsPlaying);
        }

        [UnityTest] public IEnumerator WaitingLoopKeepsItsLayersAndThePause()
        {
            int max = GameAudioMax();
            var loop = Loop();
            var sustained = Layer(2f); sustained.loop = true;
            var start = Layer(2f); start.loop = false;
            loop.layers.Add(sustained);
            loop.layers.Add(start);
            var h = loop.Play();
            Assert.AreEqual(3, VoicesOf(loop));
            var vital = Sound(5f); vital.priority = SoundPriority.Critical; vital.maxInstances = 0;
            var handles = new SoundHandle[max];
            for (int i = 0; i < max; i++) handles[i] = vital.Play();
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.IsTrue(h.IsWaiting);
            Assert.AreEqual(2, VoicesOf(loop), "The start noise is over");
            h.Pause();
            foreach (var v in handles) v.Stop(0f);
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.IsTrue(h.IsWaiting, "Paused by its owner");
            h.Resume();
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.IsFalse(h.IsWaiting);
            int playing = 0;
            foreach (var v in GameAudio.RunnerOrNull.Active) if (v.Sound == loop && v.Source.isPlaying) playing++;
            Assert.AreEqual(2, playing);
        }

        [UnityTest] public IEnumerator ForgottenLoopsDoNotPileUp()
        {
            var loop = Loop();
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("loops are waiting"));
            for (int i = 0; i < 400; i++) loop.Play();
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.LessOrEqual(GameAudio.RunnerOrNull.Active.Count, GameAudio.RunnerOrNull.Settings.maxVoices + 130);
        }

#if UNITY_EDITOR
        static void WriteWav(string path, float seconds)
        {
            int n = (int)(seconds * 44100);
            using var w = new System.IO.BinaryWriter(System.IO.File.Create(path));
            w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + n * 2);
            w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)1);
            w.Write(44100); w.Write(88200); w.Write((short)2); w.Write((short)16);
            w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(n * 2);
            for (int i = 0; i < n; i++) w.Write((short)(Mathf.Sin(i * 0.06f) * 6000f));
        }

        [UnityTest] public IEnumerator SendFromReaperDuringPlayKeepsLoopsAndMusicGoing()
        {
            const string path = "Assets/audio_center_test_tone.wav";
            try
            {
                WriteWav(path, 3f);
                UnityEditor.AssetDatabase.ImportAsset(path);
                var clip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                var loop = Loop();
                loop.clips[0].clip = clip;
                var h = loop.Play();
                var track = Track(3f, 120f);
                track.layers[0].clip = clip;
                GameAudio.Music.Play(track);
                yield return new WaitForSecondsRealtime(1f);
                Assert.IsTrue(Voice(h).Source.isPlaying);
                WriteWav(path, 1f);
                UnityEditor.AssetDatabase.ImportAsset(path, UnityEditor.ImportAssetOptions.ForceUpdate);
                yield return new WaitForSecondsRealtime(1f);
                Assert.IsTrue(h.IsPlaying, "The loop is gone");
                Assert.IsTrue(Voice(h).Source.isPlaying, "The loop is silent");
                Assert.AreEqual(1f, Voice(h).Source.clip.length, 0.01f);
                int music = 0;
                foreach (var s in GameAudio.RunnerOrNull.GetComponentsInChildren<AudioSource>()) if (s.isPlaying && s.clip == clip) music++;
                Assert.AreEqual(2, music, "The music is silent");
            }
            finally { UnityEditor.AssetDatabase.DeleteAsset(path); }
        }
#endif

        static int GameAudioMax() { GameAudio.StopAll(); _ = GameAudio.Listener; return GameAudio.RunnerOrNull.Settings.maxVoices; }

        [Test] public void CooldownAndProbabilityRefuse()
        {
            var s = Sound(); s.cooldown = 1f;
            Assert.IsTrue(s.Play().IsPlaying);
            Assert.IsFalse(s.Play().IsPlaying);
            var never = Sound(); never.probability = 0f;
            Assert.IsFalse(never.Play().IsPlaying);
        }

        [Test] public void FarOneShotsDoNotUseAVoice([Values(SpaceMode.World2D, SpaceMode.World3D)] SpaceMode space)
        {
            var s = Sound(); s.space = space; s.maxDistance = 10f;
            Assert.IsFalse(s.Play(new Vector3(20, 0, 0)).IsPlaying);
            Assert.IsTrue(s.Play(new Vector3(5, 0, 0)).IsPlaying);
            Assert.AreEqual(space == SpaceMode.World2D, s.Play(new Vector3(0, 0, 50)).IsPlaying, "2D ignores depth");
        }

        [Test] public void TwoDimensionalSoundsPanAndFade()
        {
            var s = Sound(); s.space = SpaceMode.World2D; s.minDistance = 1f; s.maxDistance = 10f;
            var right = Voice(s.Play(new Vector3(6, 0, 0)));
            var left = Voice(s.Play(new Vector3(-3, 0, 0)));
            Assert.Greater(right.Source.panStereo, 0.3f);
            Assert.Less(left.Source.panStereo, -0.1f);
            Assert.Less(right.Source.volume, left.Source.volume);
            Assert.AreEqual(0f, right.Source.spatialBlend);
        }

        [Test] public void VoiceKeepsNothingFromTheSoundBefore()
        {
            var odd = Sound(); odd.space = SpaceMode.World2D; odd.loop = true; odd.pitch = new Vector2(7, 7);
            var h = odd.Play(new Vector3(5, 0, 0)); h.SetPitch(3); h.SetVolume(0.2f);
            h.Stop(0f);
            var clean = Voice(Sound().Play());
            Assert.AreEqual(1f, clean.Source.pitch, 1e-4f);
            Assert.AreEqual(1f, clean.Source.volume, 1e-4f);
            Assert.AreEqual(0f, clean.Source.panStereo);
            Assert.IsFalse(clean.Source.loop);
        }

        [UnityTest] public IEnumerator LoopStopsWhenItsOwnerIsDestroyed()
        {
            var owner = new GameObject("owner");
            var s = Sound(); s.loop = true;
            var h = s.PlayAttached(owner.transform);
            yield return null;
            Object.Destroy(owner);
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.IsFalse(h.IsPlaying);
        }

        [UnityTest] public IEnumerator BusVolumeMuteAndParentApply()
        {
            var master = Bus("master"); var sfx = Bus("sfx"); sfx.parent = master;
            var s = Sound(); s.bus = sfx; s.loop = true;
            var v = Voice(s.Play());
            sfx.Volume = 0.5f; master.Volume = 0.5f;
            yield return null; yield return null;
            Assert.AreEqual(0.25f, v.Source.volume, 0.01f);
            master.Muted = true;
            yield return null; yield return null;
            Assert.AreEqual(0f, v.Source.volume);
            master.Muted = false;
            yield return null; yield return null;
            Assert.AreEqual(0.25f, v.Source.volume, 0.01f, "unmute returns to the player's volume");
        }

        [UnityTest] public IEnumerator DialogueDucksMusicAndReleases()
        {
            var voice = Bus("voice"); var music = Bus("music");
            music.ducking.Add(new DuckRule { whenPlaying = voice, amountDb = -12f, attack = 0.05f, release = 0.05f });
            var bed = Sound(); bed.bus = music; bed.loop = true;
            var line = Sound(0.4f); line.bus = voice;
            var v = Voice(bed.Play());
            line.Play();
            yield return new WaitForSecondsRealtime(0.25f);
            Assert.AreEqual(Decibels.ToLinear(-12f), v.Source.volume, 0.01f);
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.AreEqual(1f, v.Source.volume, 0.01f);
        }

        [UnityTest] public IEnumerator ParameterShapesOneSoundOnly()
        {
            var p = ScriptableObject.CreateInstance<AudioParameter>(); p.max = 100f; p.smoothing = 0f;
            var s = Sound(); s.loop = true;
            s.parameters.Add(new ParameterBinding { parameter = p, target = ParameterTarget.PitchSemitones, curve = AnimationCurve.Linear(0, 0, 1, 12) });
            var a = s.Play(); var b = s.Play();
            a.SetParameter(p, 100f);
            yield return null; yield return null;
            Assert.AreEqual(2f, Voice(a).Source.pitch, 0.01f);
            Assert.AreEqual(1f, Voice(b).Source.pitch, 0.01f);
        }

        [UnityTest] public IEnumerator PauseHoldsGameSoundsButNotUI()
        {
            var ui = Bus("ui"); ui.pausesWithGame = false;
            var game = Sound(0.3f); var menu = Sound(0.3f); menu.bus = ui;
            var g = game.Play(); var m = menu.Play();
            Time.timeScale = 0f;
            yield return new WaitForSecondsRealtime(0.8f);
            Assert.IsTrue(g.IsPlaying, "paused, not finished");
            Assert.IsFalse(m.IsPlaying, "played through");
            Time.timeScale = 1f;
            yield return new WaitForSecondsRealtime(0.8f);
            Assert.IsFalse(g.IsPlaying);
        }

        [UnityTest] public IEnumerator MixStateLowersAndRestores()
        {
            var bus = Bus("fx"); var state = ScriptableObject.CreateInstance<MixState>();
            state.fadeIn = state.fadeOut = 0.05f;
            state.changes.Add(new MixState.BusChange { bus = bus, changeDb = -20f });
            var s = Sound(); s.bus = bus; s.loop = true;
            var v = Voice(s.Play());
            state.Push(); state.Push(); state.Pop();
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.AreEqual(0.1f, v.Source.volume, 0.01f, "one holder is left");
            state.Pop();
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.AreEqual(1f, v.Source.volume, 0.01f);
        }

        [UnityTest] public IEnumerator MusicLayersStaySampleLocked()
        {
            var t = Track(0.5f, 120f);
            GameAudio.Music.Intensity = 1f;
            GameAudio.Music.Play(t);
            yield return new WaitForSecondsRealtime(1.8f); // Past several loops.
            var deck = GameAudio.Music.Current;
            Assert.IsTrue(deck.layers[0].isPlaying);
            int a = deck.layers[0].timeSamples, b = deck.layers[1].timeSamples;
            Assert.AreEqual(a, b, 1);
        }

        [UnityTest] public IEnumerator IntensityOpensLayers()
        {
            GameAudio.Music.Intensity = 0f;
            GameAudio.Music.Play(Track(1f, 120f), MusicSync.Immediate, 0f);
            yield return new WaitForSecondsRealtime(0.3f);
            var deck = GameAudio.Music.Current;
            Assert.AreEqual(0f, deck.layers[1].volume);
            GameAudio.Music.Intensity = 1f;
            yield return null; yield return null;
            Assert.Greater(deck.layers[1].volume, 0.5f);
        }

        [UnityTest] public IEnumerator TransitionWaitsForTheBar()
        {
            var a = Track(4f, 240f); var b = Track(4f, 240f); // One bar is one second.
            GameAudio.Music.Play(a);
            yield return new WaitForSecondsRealtime(0.5f);
            var first = GameAudio.Music.Current;
            GameAudio.Music.Play(b, MusicSync.NextBar, 0f);
            var second = GameAudio.Music.Current;
            Assert.AreNotSame(first, second);
            Assert.AreEqual(1.0, second.refDsp - first.refDsp, 1e-6);
            yield return new WaitForSecondsRealtime(1.2f);
            Assert.IsTrue(second.layers[0].isPlaying);
            Assert.IsFalse(first.inUse);
            Assert.AreSame(b, GameAudio.Music.Track);
        }

        [UnityTest] public IEnumerator ReplacingAQueuedTrackKeepsTheFirstUntilTheBar()
        {
            var a = Track(4f, 240f); var b = Track(4f, 240f); var c = Track(4f, 240f);
            GameAudio.Music.Play(a);
            yield return new WaitForSecondsRealtime(0.4f);
            GameAudio.Music.Play(b, MusicSync.NextBar, 0f);
            GameAudio.Music.Play(c, MusicSync.NextBar, 0f);
            yield return new WaitForSecondsRealtime(1.3f);
            Assert.AreSame(c, GameAudio.Music.Track);
            int used = 0;
            foreach (var d in GameAudio.Music.Decks) if (d.inUse) used++;
            Assert.AreEqual(1, used);
        }

        [UnityTest] public IEnumerator MusicPauseKeepsItsPlace()
        {
            GameAudio.Music.Play(Track(4f, 120f));
            yield return new WaitForSecondsRealtime(0.6f);
            GameAudio.Paused = true;
            double before = GameAudio.Music.BeatPosition;
            yield return new WaitForSecondsRealtime(0.7f);
            Assert.AreEqual(before, GameAudio.Music.BeatPosition, 1e-6);
            GameAudio.Paused = false;
            yield return new WaitForSecondsRealtime(0.4f);
            var deck = GameAudio.Music.Current;
            double heard = deck.layers[0].timeSamples / 44100.0 * 2.0;
            Assert.AreEqual(GameAudio.Music.BeatPosition, heard, 0.15, "clock and sound agree");
        }

        [UnityTest] public IEnumerator DialogueSpeaksOneLineAtATime()
        {
            var a = Sound(0.2f); var b = Sound(0.2f);
            GameAudio.Dialogue.Say(a); GameAudio.Dialogue.Say(b);
            Assert.AreEqual(1, GameAudio.CountPlaying(a));
            Assert.AreEqual(0, GameAudio.CountPlaying(b));
            yield return new WaitForSecondsRealtime(0.36f);
            Assert.AreEqual(1, GameAudio.CountPlaying(b));
        }

        [UnityTest] public IEnumerator PlayDoesNotAllocateOnceWarm()
        {
            var s = Sound(0.1f); s.space = SpaceMode.World3D; s.maxInstances = 4;
            s.clips.Add(new ClipEntry { clip = Tone(0.1f) });
            // Real time between plays, so the voices given up by earlier plays are back in the pool.
            for (int i = 0; i < 12; i++) { s.Play(Vector3.one); yield return new WaitForSecondsRealtime(0.05f); }
            TestDelegate play = () => s.Play(Vector3.one);
            Assert.That(play, Is.Not.AllocatingGCMemory());
        }

        static SoundLayer Layer(float seconds, float delay = 0f) => new SoundLayer
        {
            clips = { new ClipEntry { clip = Tone(seconds) } }, delay = new Vector2(delay, delay)
        };

        static int VoicesOf(SoundEvent s)
        {
            int count = 0;
            foreach (var v in GameAudio.RunnerOrNull.Active) if (v.InUse && v.Sound == s) count++;
            return count;
        }

        [UnityTest] public IEnumerator LayersCountAsOneSoundAndShareTheHandle()
        {
            var s = Sound(0.15f);
            s.fadeOut = 0f;
            s.maxInstances = 1;
            s.layers.Add(Layer(2f));
            var h = s.Play();
            Assert.AreEqual(2, VoicesOf(s));
            Assert.AreEqual(1, GameAudio.CountPlaying(s));
            h.SetVolume(0.5f);
            foreach (var v in GameAudio.RunnerOrNull.Active) Assert.AreEqual(0.5f, v.UserGain);
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.IsTrue(h.IsPlaying, "The main clip ended, but the layer is still heard");
            Assert.AreEqual(1, GameAudio.CountPlaying(s));
            h.Stop();
            yield return null;
            Assert.IsFalse(h.IsPlaying);
            Assert.AreEqual(0, VoicesOf(s));
        }

        [UnityTest] public IEnumerator BurstPlaysEveryRepeatAndThenEnds()
        {
            var s = Sound(0.05f);
            s.repeats = new Vector2Int(4, 4);
            s.repeatGap = new Vector2(0.15f, 0.15f);
            var h = s.Play();
            Assert.AreEqual(4, VoicesOf(s));
            yield return new WaitForSecondsRealtime(0.33f);
            Assert.IsTrue(h.IsPlaying);
            yield return new WaitForSecondsRealtime(0.8f);
            Assert.IsFalse(h.IsPlaying);
        }

        [UnityTest] public IEnumerator PausingHoldsTheRestOfABurst()
        {
            var s = Sound(0.05f);
            s.repeats = new Vector2Int(2, 2);
            s.repeatGap = new Vector2(0.4f, 0.4f);
            var h = s.Play();
            yield return new WaitForSecondsRealtime(0.15f);
            GameAudio.Paused = true;
            yield return new WaitForSecondsRealtime(0.7f);
            Assert.IsTrue(h.IsPlaying, "The second shot must wait for the pause to end");
            foreach (var v in GameAudio.RunnerOrNull.Active) Assert.IsFalse(v.Source.isPlaying);
            GameAudio.Paused = false;
            bool heard = false;
            for (float t = 0; t < 1f && h.IsPlaying; t += Time.unscaledDeltaTime)
            {
                foreach (var v in GameAudio.RunnerOrNull.Active) heard |= v.Lead != null && v.Source.timeSamples > 0;
                yield return null;
            }
            Assert.IsTrue(heard);
            Assert.IsFalse(h.IsPlaying);
        }

        [UnityTest] public IEnumerator LayerFollowsItsGameValue()
        {
            var p = ScriptableObject.CreateInstance<AudioParameter>(); p.smoothing = 0f;
            var s = Sound(3f);
            s.loop = true;
            var layer = Layer(3f);
            layer.parameter = p;
            s.layers.Add(layer);
            var h = s.Play();
            var part = GameAudio.RunnerOrNull.Active[1];
            yield return null;
            Assert.AreEqual(0f, part.Gain, 1e-3f);
            h.SetParameter(p, 0.5f);
            yield return null; yield return null;
            Assert.AreEqual(0.5f, part.Gain, 1e-3f);
            h.Stop(0f);

            s.loop = false;
            s.Play();
            Assert.AreEqual(1, VoicesOf(s), "A silent one-shot layer needs no voice");
        }

        [Test] public void RandomStartAndCutReachTheSource()
        {
            var s = Sound(4f);
            s.loop = true;
            s.maxInstances = 0;
            s.randomStart = 1f;
            s.lowPassHz = new Vector2(1000f, 1000f);
            s.pan = new Vector2(-0.5f, -0.5f);
            int moved = 0;
            for (int i = 0; i < 5; i++)
            {
                var v = Voice(s.Play());
                if (v.Source.timeSamples > 100) moved++;
                Assert.AreEqual(1000f, v.Source.GetComponent<AudioLowPassFilter>().cutoffFrequency, 1f);
                Assert.AreEqual(-0.5f, v.Source.panStereo, 1e-3f);
            }
            Assert.GreaterOrEqual(moved, 4);
        }

        [Test] public void FarSoundsLoseTheirHighs()
        {
            var s = Sound(1f);
            s.space = SpaceMode.World3D;
            s.farLowPassHz = 2000f;
            float Cut(float x) => Voice(s.Play(Vector3.right * x)).Source.GetComponent<AudioLowPassFilter>().cutoffFrequency;
            Assert.Greater(Cut(1f), 21000f);
            Assert.Less(Cut(s.maxDistance - 0.5f), 2500f);
        }

        [UnityTest] public IEnumerator LayeredBurstAllocatesNothing()
        {
            var s = Sound(0.02f);
            s.repeats = new Vector2Int(2, 2);
            s.repeatGap = new Vector2(0.01f, 0.01f);
            s.randomShape = RandomShape.MostlyMiddle;
            s.drift.volumeDb = 3f;
            s.layers.Add(Layer(0.02f));
            for (int i = 0; i < 12; i++) { s.Play(); yield return new WaitForSecondsRealtime(0.15f); }
            TestDelegate play = () => s.Play();
            Assert.That(play, Is.Not.AllocatingGCMemory());
        }

        [Test] public void SwitchRemembersTheSelectedCase()
        {
            var a = Sound(); var b = Sound();
            var sw = ScriptableObject.CreateInstance<SoundSwitch>();
            sw.cases.Add(new SoundSwitch.Case { name = "A", sound = a });
            sw.cases.Add(new SoundSwitch.Case { name = "B", sound = b });
            Assert.AreSame(a, sw.Play().Sound);
            sw.Select("B");
            Assert.AreSame(b, sw.Play().Sound);
        }

        [TestCase(true)] [TestCase(false)]
        public void OnlyWallsBlockSound(bool is3D)
        {
            GameObject Box(Vector3 at, bool trigger)
            {
                var go = new GameObject("Box");
                go.transform.position = at;
                if (is3D) go.AddComponent<BoxCollider>().isTrigger = trigger;
                else go.AddComponent<BoxCollider2D>().isTrigger = trigger;
                return go;
            }
            void Sync() { if (is3D) Physics.SyncTransforms(); else Physics2D.SyncTransforms(); }
            bool Blocked() { Sync(); return Occlusion.Blocked(Vector3.zero, Vector3.right * 10f, is3D, 1); }

            var made = new[] { Box(Vector3.right * 10f, false), Box(Vector3.zero, false), Box(Vector3.right * 5f, true) };
            Assert.IsFalse(Blocked(), "The bodies at both ends and a trigger must not block");
            var wall = Box(Vector3.right * 5f, false);
            Assert.IsTrue(Blocked(), "A wall must block");
            Object.DestroyImmediate(wall);
            foreach (var go in made) Object.DestroyImmediate(go);
        }
    }
}
