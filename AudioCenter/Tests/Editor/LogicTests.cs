using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace AudioCenter.Tests
{
    public class LogicTests
    {
        static List<ClipEntry> Clips(params float[] weights)
        {
            var list = new List<ClipEntry>();
            foreach (float w in weights)
                list.Add(new ClipEntry { clip = AudioClip.Create("c", 100, 1, 44100, false), weight = w });
            return list;
        }

        static System.Func<float> Rolls(int seed)
        {
            var random = new System.Random(seed);
            return () => (float)random.NextDouble() * 0.99999f;
        }

        [Test] public void NoRepeatNeverRepeats()
        {
            var picker = new ClipPicker(); var clips = Clips(1, 1, 1); var roll = Rolls(1);
            int last = -1;
            for (int i = 0; i < 500; i++)
            {
                int next = picker.Next(clips, PlayOrder.RandomNoRepeat, roll);
                Assert.AreNotEqual(last, next);
                last = next;
            }
        }

        [Test] public void AvoidLastKeepsRecentClipsAway()
        {
            var picker = new ClipPicker(); var clips = Clips(1, 1, 1, 1, 1); var roll = Rolls(5);
            var recent = new Queue<int>();
            for (int i = 0; i < 500; i++)
            {
                int next = picker.Next(clips, PlayOrder.RandomNoRepeat, roll, 3);
                Assert.IsFalse(recent.Contains(next));
                recent.Enqueue(next);
                if (recent.Count > 3) recent.Dequeue();
            }
            // Asking for more than there are clips must still play something.
            Assert.GreaterOrEqual(picker.Next(Clips(1, 1), PlayOrder.RandomNoRepeat, roll, 16), 0);
        }

        [Test] public void MostlyMiddleStaysInsideTheRangeAndNearTheCentre()
        {
            var roll = Rolls(6);
            int even = 0, middle = 0;
            for (int i = 0; i < 4000; i++)
            {
                if (Mathf.Abs(Dice.Pick(new Vector2(-1, 1), RandomShape.Even, roll)) < 0.5f) even++;
                float v = Dice.Pick(new Vector2(-1, 1), RandomShape.MostlyMiddle, roll);
                Assert.That(v, Is.InRange(-1f, 1f));
                if (Mathf.Abs(v) < 0.5f) middle++;
            }
            Assert.That(even, Is.InRange(1800, 2200));
            Assert.Greater(middle, 3000);
        }

        static SoundEvent Sound(int clips)
        {
            var s = ScriptableObject.CreateInstance<SoundEvent>();
            s.clips = Clips(new float[clips]);
            foreach (var c in s.clips) c.weight = 1f;
            s.volumeDb = s.pitch = Vector2.zero;
            return s;
        }

        [Test] public void LayersAndBurstsArePlannedInOrder()
        {
            var s = Sound(2);
            s.repeats = new Vector2Int(3, 3);
            s.repeatGap = new Vector2(0.1f, 0.1f);
            s.repeatSpeedUp = 0.5f;
            s.repeatVolumeDb = -3f;
            s.layers.Add(new SoundLayer { name = "Click", clips = Clips(1), timing = LayerTiming.FirstOnly });
            s.layers.Add(new SoundLayer { name = "Tail", clips = Clips(1), timing = LayerTiming.LastOnly, delay = new Vector2(0.2f, 0.2f) });
            s.layers.Add(new SoundLayer { name = "Muted", clips = Clips(1), muted = true });
            s.layers.Add(new SoundLayer { name = "Never", clips = Clips(1), chance = 0f });

            var plan = new PartPlan[SoundRoller.MaxParts];
            int count = new SoundRoller().Roll(s, plan, Rolls(7));
            Assert.AreEqual(5, count, "Three shots, one click, one tail");
            Assert.AreEqual("Click", plan[1].layer.name);
            Assert.AreEqual(0.1f, plan[2].delay, 1e-4f);
            Assert.AreEqual(0.15f, plan[3].delay, 1e-4f, "The second gap is half the first");
            Assert.AreEqual(-6f, plan[3].db, 1e-4f);
            Assert.AreEqual("Tail", plan[4].layer.name);
            Assert.AreEqual(0.35f, plan[4].delay, 1e-4f);
        }

        [Test] public void BurstCountCoversItsWholeRangeAndNeverOverflows()
        {
            var s = Sound(1);
            s.repeats = new Vector2Int(2, 4);
            var plan = new PartPlan[SoundRoller.MaxParts]; var roller = new SoundRoller(); var roll = Rolls(8);
            var seen = new int[6];
            for (int i = 0; i < 900; i++) seen[roller.Roll(s, plan, roll)]++;
            Assert.AreEqual(0, seen[1] + seen[5]);
            foreach (int n in new[] { 2, 3, 4 }) Assert.That(seen[n], Is.InRange(230, 370));
            s.repeats = new Vector2Int(16, 16);
            s.layers.Add(new SoundLayer { clips = Clips(1) });
            Assert.AreEqual(SoundRoller.MaxParts, roller.Roll(s, plan, roll));
            s.loop = true;
            Assert.AreEqual(2, roller.Roll(s, plan, roll), "A loop does not repeat");
        }

        [Test] public void DriftStaysInRangeAndMoves()
        {
            foreach (DriftShape shape in System.Enum.GetValues(typeof(DriftShape)))
            {
                var d = new SoundDrift { shape = shape, seconds = 1f };
                float low = 1f, high = 0f;
                for (int i = 0; i < 2000; i++)
                {
                    float v = d.Evaluate(i * 0.05f, 0.37f);
                    low = Mathf.Min(low, v); high = Mathf.Max(high, v);
                }
                Assert.GreaterOrEqual(low, 0f); Assert.LessOrEqual(high, 1f);
                Assert.Greater(high - low, 0.7f, shape.ToString());
            }
        }

        [Test] public void ParameterCanRiseFastAndFallSlowly()
        {
            var p = ScriptableObject.CreateInstance<AudioParameter>();
            p.smoothing = 0f; p.separateFall = true; p.fallSmoothing = 2f;
            Assert.AreEqual(1f, p.Smooth(0f, 1f, 0.1f));
            Assert.AreEqual(0.95f, p.Smooth(1f, 0f, 0.1f), 1e-4f);
        }

        [Test] public void SwitchPicksByNameAndByValue()
        {
            var sw = ScriptableObject.CreateInstance<SoundSwitch>();
            var wood = Sound(1); var metal = Sound(1); var other = Sound(1);
            sw.cases.Add(new SoundSwitch.Case { name = "Wood", from = 0f, sound = wood });
            sw.cases.Add(new SoundSwitch.Case { name = "Metal", from = 5f, sound = metal });
            sw.fallback = other;
            Assert.AreSame(metal, sw.ForName("metal"));
            Assert.AreSame(other, sw.ForName("Glass"));
            Assert.AreSame(wood, sw.ForValue(4.9f));
            Assert.AreSame(metal, sw.ForValue(5f));
            Assert.AreSame(other, sw.ForValue(-1f));
            Assert.AreSame(wood, sw.Current);
        }

        [Test] public void ShufflePlaysEveryClipBeforeRepeating()
        {
            var picker = new ClipPicker(); var clips = Clips(1, 1, 1, 1); var roll = Rolls(2);
            int last = -1;
            for (int round = 0; round < 50; round++)
            {
                var seen = new HashSet<int>();
                for (int i = 0; i < 4; i++)
                {
                    int next = picker.Next(clips, PlayOrder.Shuffle, roll);
                    Assert.AreNotEqual(last, next);
                    seen.Add(last = next);
                }
                Assert.AreEqual(4, seen.Count);
            }
        }

        [Test] public void SequenceRunsInOrderAndSkipsEmptySlots()
        {
            var picker = new ClipPicker(); var clips = Clips(1, 1, 1);
            clips[1].clip = null;
            var order = new List<int>();
            for (int i = 0; i < 4; i++) order.Add(picker.Next(clips, PlayOrder.Sequence, Rolls(3)));
            CollectionAssert.AreEqual(new[] { 0, 2, 0, 2 }, order);
        }

        [Test] public void WeightChangesHowOftenAClipPlays()
        {
            var picker = new ClipPicker(); var clips = Clips(3, 1); var roll = Rolls(4);
            int first = 0;
            for (int i = 0; i < 4000; i++) if (picker.Next(clips, PlayOrder.Random, roll) == 0) first++;
            Assert.AreEqual(0.75f, first / 4000f, 0.03f);
        }

        [Test] public void EmptyListGivesNothing() =>
            Assert.AreEqual(-1, new ClipPicker().Next(new List<ClipEntry>(), PlayOrder.Random, Rolls(5)));

        [Test] public void DecibelsConvertBothWays()
        {
            Assert.AreEqual(1f, Decibels.ToLinear(0f), 1e-5f);
            Assert.AreEqual(0.5f, Decibels.ToLinear(-6.0206f), 1e-4f);
            Assert.AreEqual(0f, Decibels.ToLinear(-60f));
            Assert.AreEqual(-12f, Decibels.FromLinear(Decibels.ToLinear(-12f)), 1e-3f);
            Assert.AreEqual(Decibels.Silence, Decibels.FromLinear(0f));
            Assert.AreEqual(2f, Decibels.SemitonesToPitch(12f), 1e-4f);
        }

        [TestCase(Falloff.Natural)] [TestCase(Falloff.Linear)]
        public void FalloffGoesFromFullToSilent(Falloff falloff)
        {
            Assert.AreEqual(1f, Attenuation.Evaluate(falloff, 2, 20, 1));
            Assert.AreEqual(0f, Attenuation.Evaluate(falloff, 2, 20, 20));
            float previous = 1f;
            for (float d = 2; d <= 20; d += 0.5f)
            {
                float g = Attenuation.Evaluate(falloff, 2, 20, d);
                Assert.LessOrEqual(g, previous);
                previous = g;
            }
        }

        [Test] public void UnityCurveMatchesTheFormula()
        {
            var curve = Attenuation.BuildCurve(Falloff.Natural, 2, 30);
            for (float d = 2; d <= 30; d += 0.7f)
                Assert.AreEqual(Attenuation.Evaluate(Falloff.Natural, 2, 30, d), curve.Evaluate(d / 30f), 0.03f, "distance " + d);
        }

        [TestCase(5.2, MusicSync.NextBeat, 6)] [TestCase(5.2, MusicSync.NextBar, 8)]
        [TestCase(8.0, MusicSync.NextBar, 8)] [TestCase(5.2, MusicSync.Immediate, 5.2)]
        [TestCase(5.2, MusicSync.EndOfTrack, 20)] [TestCase(20.5, MusicSync.EndOfTrack, 36)]
        public void MusicBoundaries(double now, MusicSync sync, double expected) =>
            Assert.AreEqual(expected, MusicClock.NextBoundary(now, sync, 4, 4, 16, true), 1e-6);
    }
}
