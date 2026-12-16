using System;
using System.Linq;
using NUnit.Framework;
using AudioCenter.Editing;
using UnityEngine;

namespace AudioCenter.Tests
{
    public class EditorTests
    {
        static AudioClip Clip(string name, float seconds = 0.01f) => AudioClip.Create(name, (int)(seconds * 8000), 1, 8000, false);

        [TestCase("step_grass_01", "step_grass")] [TestCase("step_grass (2)", "step_grass")]
        [TestCase("Jump3", "Jump")] [TestCase("coin", "coin")] [TestCase("01", "01")]
        public void NumbersAreCutFromNames(string file, string expected) => Assert.AreEqual(expected, ClipImport.BaseName(file));

        [TestCase("battle_140bpm_drive", 140)] [TestCase("Theme BPM 98", 98)] [TestCase("theme_98", 0)]
        public void TempoIsReadFromNames(string file, int expected) => Assert.AreEqual(expected, ClipImport.TempoIn(file));

        [Test]
        public void WanderNeverStandsStill([Values(0f, 0.3f, 0.5f, 0.777f)] float offset)
        {
            var drift = new SoundDrift { seconds = 4f };
            float min = 1f, max = 0f;
            for (int start = 0; start < 20; start++)
            {
                float low = 1f, high = 0f;
                for (int i = 0; i <= 40; i++)
                {
                    float v = drift.Evaluate(start * 4f + i * 0.2f, offset);
                    low = Mathf.Min(low, v); high = Mathf.Max(high, v);
                }
                Assert.Greater(high - low, 0.05f, $"stands still around {start * 4} s");
                min = Mathf.Min(min, low); max = Mathf.Max(max, high);
            }
            Assert.Less(min, 0.2f);
            Assert.Greater(max, 0.8f);
        }

        [Test] public void NumberedFilesBecomeOneSound()
        {
            var groups = ClipImport.Plan(new[] { Clip("hit_02"), Clip("hit_01"), Clip("coin"), null });
            CollectionAssert.AreEquivalent(new[] { "hit", "coin" }, groups.Select(g => g.name));
            Assert.AreEqual(2, groups.Single(g => g.name == "hit").clips.Count);
        }

        [Test] public void LongFilesOfOneLengthBecomeOneTrack()
        {
            var groups = ClipImport.Plan(new[] { Clip("town_bass", 30f), Clip("town_drums", 30f), Clip("boss", 40f), Clip("rain_loop", 30f) });
            var town = groups.Single(g => g.name == "town");
            Assert.IsTrue(town.music);
            Assert.AreEqual(2, town.clips.Count);
            Assert.IsTrue(groups.Single(g => g.name == "boss").music);
            Assert.IsFalse(groups.Single(g => g.name == "rain_loop").music);
        }

        [Test] public void LayersFromReaperFindTheirPlace()
        {
            var sound = ScriptableObject.CreateInstance<SoundEvent>();
            System.Func<string, System.Func<AudioClip, bool>> part = p => c => c.name.EndsWith("_" + p);
            void Add(string name, string layer, bool expectNew)
            {
                ReaperBridge.Home(sound, layer, part(layer), out bool isNew).Add(new ClipEntry { clip = Clip(name + "_" + layer) });
                Assert.AreEqual(expectNew, isNew, name + " " + layer);
            }
            Add("sword_01", "body", false); // An empty sound: the first layer is the sound itself.
            Add("sword_01", "metal_ring", true);
            Add("sword_02", "body", false);
            Add("sword_02", "metal_ring", false);
            Assert.AreEqual(2, sound.clips.Count);
            Assert.AreEqual(1, sound.layers.Count);
            Assert.AreEqual(2, sound.layers[0].clips.Count);
            sound.layers[0].clips.Clear();
            ReaperBridge.Home(sound, "metal_ring", c => false, out bool again); // Found by name.
            Assert.IsFalse(again);
            UnityEngine.Object.DestroyImmediate(sound);
        }

        [Test] public void ExampleAudioIsCleanAndLoopsOnTheBeat()
        {
            foreach (var pair in ExampleSynth.All())
            {
                Assert.IsFalse(pair.Value.data.Any(x => float.IsNaN(x) || Math.Abs(x) > 1f), pair.Key + " clips or is broken");
                Assert.Greater(pair.Value.data.Max(), 0.01f, pair.Key + " is silent");
                int bpm = ClipImport.TempoIn(pair.Key);
                if (bpm == 0) continue;
                double bars = pair.Value.data.Length / pair.Value.channels / 44100.0 * bpm / 60.0 / 4.0;
                Assert.AreEqual(Math.Round(bars), bars, 0.0001, pair.Key + " does not end on a bar");
            }
        }
    }
}
