using System.Collections.Generic;

namespace AudioCenter
{
    /// <summary>Plays spoken lines one at a time.</summary>
    public sealed class DialoguePlayer
    {
        struct Line { public SoundEvent sound; public int priority; }

        internal static readonly DialoguePlayer Silent = new DialoguePlayer(true);

        readonly List<Line> queue = new List<Line>();
        readonly bool silent;
        SoundHandle current;

        internal DialoguePlayer(bool silent = false) => this.silent = silent;

        public bool IsSpeaking => current.IsPlaying;
        public int Waiting => queue.Count;

        /// <param name="priority">Higher goes first in the queue.</param>
        public void Say(SoundEvent line, DialogueMode mode = DialogueMode.Queue, int priority = 0)
        {
            if (silent || line == null) return;
            if (mode == DialogueMode.SkipIfBusy && (IsSpeaking || queue.Count > 0)) return;
            if (mode == DialogueMode.Interrupt)
            {
                queue.Clear();
                current.Stop(0.05f);
                current = line.Play();
                return;
            }
            int at = queue.Count;
            while (at > 0 && queue[at - 1].priority < priority) at--;
            queue.Insert(at, new Line { sound = line, priority = priority });
            Tick();
        }

        public void Stop()
        {
            queue.Clear();
            current.Stop();
        }

        internal void Tick()
        {
            if (queue.Count == 0 || IsSpeaking || GameAudio.Paused) return;
            var line = queue[0].sound;
            queue.RemoveAt(0);
            current = line.Play();
        }
    }
}
