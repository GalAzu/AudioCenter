using UnityEngine;

namespace AudioCenter
{
    /// <summary>How random values are spread inside their range.</summary>
    public enum RandomShape
    {
        /// <summary>Every value in the range is equally likely.</summary>
        Even,
        /// <summary>Values near the middle come up most, extremes rarely. Sounds closer to a human performance.</summary>
        MostlyMiddle
    }

    internal static class Dice
    {
        public static float Pick(Vector2 range, RandomShape shape, System.Func<float> roll)
        {
            if (range.x == range.y) return range.x;
            float t = shape == RandomShape.Even ? roll() : (roll() + roll() + roll()) / 3f;
            return Mathf.Lerp(range.x, range.y, t);
        }

        /// <summary>Picks by octave and not by hertz, because that is how hearing works.</summary>
        public static float PickHz(Vector2 range, RandomShape shape, System.Func<float> roll)
        {
            if (range.x == range.y) return range.x;
            float t = Pick(new Vector2(0f, 1f), shape, roll);
            return BlendHz(range.x, range.y, t);
        }

        public static float BlendHz(float from, float to, float t) => from * Mathf.Pow(to / from, t);
    }
}
