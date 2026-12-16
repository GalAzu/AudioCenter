using System;
using System.Collections.Generic;

namespace AudioCenter
{
    /// <summary>Musical time arithmetic. Beats are counted from the start of the track, intro included.</summary>
    public static class MusicClock
    {
        /// <summary>The first allowed beat at or after <paramref name="earliest"/>.</summary>
        /// <param name="loopBeats">Length of the looping part, or of the whole body when it does not loop.</param>
        public static double NextBoundary(double earliest, MusicSync sync, int beatsPerBar,
            double introBeats, double loopBeats, bool loops, IReadOnlyList<float> exits = null)
        {
            const double tolerance = 1e-4;
            if (sync == MusicSync.NextCue)
            {
                if (exits == null || exits.Count == 0) sync = MusicSync.NextBar; // No cues were marked, so do the next best thing.
                else
                {
                    double best = double.MaxValue;
                    for (int i = 0; i < exits.Count; i++)
                    {
                        double cue = exits[i];
                        if (cue < earliest - tolerance)
                        {
                            if (!loops || loopBeats <= 0 || cue < introBeats - tolerance) continue;
                            cue += Math.Ceiling((earliest - cue - tolerance) / loopBeats) * loopBeats;
                        }
                        if (cue < best) best = cue;
                    }
                    if (best < double.MaxValue) return best;
                    sync = MusicSync.EndOfTrack;
                }
            }
            switch (sync)
            {
                case MusicSync.NextBeat:
                    return Math.Ceiling(earliest - tolerance);
                case MusicSync.NextBar:
                    int bar = Math.Max(1, beatsPerBar);
                    return Math.Ceiling((earliest - tolerance) / bar) * bar;
                case MusicSync.EndOfTrack:
                    double end = introBeats + loopBeats;
                    if (loopBeats <= 0 || earliest <= end + tolerance || !loops) return Math.Max(earliest, end);
                    return introBeats + Math.Ceiling((earliest - introBeats - tolerance) / loopBeats) * loopBeats;
                default:
                    return earliest;
            }
        }
    }
}
