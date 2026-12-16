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
