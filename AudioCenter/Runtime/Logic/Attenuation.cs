using UnityEngine;

namespace AudioCenter
{
    /// <summary>Distance curves shared by the engine, the 2D mode and the editor graphs.</summary>
    public static class Attenuation
    {
        const int CurvePoints = 24;

        /// <returns>Gain from 0 to 1.</returns>
        public static float Evaluate(Falloff falloff, float min, float max, float distance)
        {
            min = Mathf.Max(0.01f, min);
            max = Mathf.Max(min + 0.01f, max);
            if (distance <= min) return 1f;
            if (distance >= max) return 0f;
            float t = (distance - min) / (max - min);
            if (falloff == Falloff.Linear) return 1f - t;
            return min / distance * (1f - t * t);
        }

        /// <summary>The same shape as a Unity rolloff curve, where time is distance divided by max.</summary>
        public static AnimationCurve BuildCurve(Falloff falloff, float min, float max)
        {
            min = Mathf.Max(0.01f, min);
            max = Mathf.Max(min + 0.01f, max);
            var keys = new Keyframe[CurvePoints];
            for (int i = 0; i < CurvePoints; i++)
            {
                // Squared spacing puts more points close by, where the curve bends most.
                float f = i / (CurvePoints - 1f);
                float distance = Mathf.Lerp(min, max, f * f);
                keys[i] = new Keyframe(distance / max, Evaluate(falloff, min, max, distance));
            }
            for (int i = 0; i < CurvePoints; i++)
            {
                keys[i].inTangent = i == 0 ? 0f : Slope(keys[i - 1], keys[i]);
                keys[i].outTangent = i == CurvePoints - 1 ? 0f : Slope(keys[i], keys[i + 1]);
            }
            return new AnimationCurve(keys);
        }

        static float Slope(Keyframe a, Keyframe b) => (b.value - a.value) / Mathf.Max(1e-5f, b.time - a.time);
    }
}
