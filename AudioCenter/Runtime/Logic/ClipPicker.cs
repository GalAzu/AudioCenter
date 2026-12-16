using System.Collections.Generic;
using UnityEngine;

namespace AudioCenter
{
    /// <summary>Chooses clips. Plain logic with no Unity audio, so it can be tested without sound.</summary>
    internal sealed class ClipPicker
    {
        const int MaxMemory = 16;

        int last = -1;
        readonly int[] recent = new int[MaxMemory];
        int recentCount, recentHead;
        readonly List<int> bag = new List<int>(8);

        public int Last => last;

        /// <param name="roll">Returns a number from 0 (included) to 1 (excluded).</param>
        /// <param name="avoid">For RandomNoRepeat: how many of the latest clips may not come up.</param>
        /// <returns>An index into entries, or -1 when nothing can play.</returns>
        public int Next(IReadOnlyList<ClipEntry> entries, PlayOrder order, System.Func<float> roll, int avoid = 1)
        {
            int usable = 0, only = -1;
            for (int i = 0; i < entries.Count; i++)
                if (Usable(entries[i], order)) { usable++; only = i; }
            if (usable == 0) return -1;
            if (usable == 1) return last = only;

            switch (order)
            {
                case PlayOrder.Sequence:
                    for (int step = 1; step <= entries.Count; step++)
                    {
                        int i = (last + step) % entries.Count;
                        if (Usable(entries[i], order)) return last = i;
                    }
                    return -1;
                case PlayOrder.Shuffle:
                    return last = FromBag(entries, roll);
                default:
                    // One clip must always stay free to play.
                    avoid = order == PlayOrder.RandomNoRepeat ? Mathf.Clamp(avoid, 1, Mathf.Min(usable - 1, MaxMemory)) : 0;
                    last = Weighted(entries, avoid, roll);
                    Remember(last);
                    return last;
            }
        }

        void Remember(int index)
        {
            recent[recentHead] = index;
            recentHead = (recentHead + 1) % MaxMemory;
            recentCount = Mathf.Min(recentCount + 1, MaxMemory);
        }

        bool IsRecent(int index, int avoid)
        {
            for (int i = 1; i <= avoid && i <= recentCount; i++)
                if (recent[(recentHead - i + MaxMemory) % MaxMemory] == index) return true;
            return false;
        }

        // Weight is a random chance, so it has no meaning for a fixed sequence.
        static bool Usable(ClipEntry e, PlayOrder order) =>
            e != null && e.clip != null && (order == PlayOrder.Sequence || e.weight > 0f);

        int Weighted(IReadOnlyList<ClipEntry> entries, int avoid, System.Func<float> roll)
        {
            float total = 0f;
            for (int i = 0; i < entries.Count; i++)
                if (!IsRecent(i, avoid) && Usable(entries[i], PlayOrder.Random)) total += entries[i].weight;

            float pick = roll() * total;
            int fallback = -1;
            for (int i = 0; i < entries.Count; i++)
            {
                if (IsRecent(i, avoid) || !Usable(entries[i], PlayOrder.Random)) continue;
                fallback = i;
                pick -= entries[i].weight;
                if (pick < 0f) return i;
            }
            return fallback;
        }

        int FromBag(IReadOnlyList<ClipEntry> entries, System.Func<float> roll)
        {
            // Clips can be removed in Play mode, so drop anything stale first.
            for (int i = bag.Count - 1; i >= 0; i--)
                if (bag[i] >= entries.Count || !Usable(entries[bag[i]], PlayOrder.Shuffle)) bag.RemoveAt(i);

            if (bag.Count == 0)
                for (int i = 0; i < entries.Count; i++)
                    if (Usable(entries[i], PlayOrder.Shuffle)) bag.Add(i);

            int slot = Mathf.Min((int)(roll() * bag.Count), bag.Count - 1);
            // A fresh bag must not open with the clip that closed the previous one.
            if (bag[slot] == last && bag.Count > 1) slot = (slot + 1) % bag.Count;
            int index = bag[slot];
            bag.RemoveAt(slot);
            return index;
        }
    }
}
