using System;
using UnityEngine;

namespace BaviShapeSliders
{
    /// <summary>
    /// The slider's snapping, as plain math. The ticks are the Mesh Editor's: the two ends, the quarters of the
    /// range, and 0 when it is inside the range; a dragged value within <see cref="TickReach"/> of one lands on it.
    /// The steps round to a multiple. Whatever the mode, a value is never left a hair short of an end: within
    /// <see cref="EndReach"/> of an end it is the end exactly, so every synced mesh reads 100, not 99.6.
    /// </summary>
    public static class ShapeSnap
    {
        /// <summary>How close a dragged value must come to a tick to land on it, in shape units (the Mesh Editor's 4).</summary>
        public const float TickReach = 4f;

        /// <summary>
        /// How close to an end a dragged value becomes the end itself, as a share of the range, with snapping off too.
        /// A slider 200 px wide moves about 0.5 units a pixel; half a pixel short of the end is still the end.
        /// </summary>
        public const float EndReach = 0.0025f;

        /// <summary>The tick values for a range: min, the three quarters, max, and 0 when inside, ascending.</summary>
        public static float[] Ticks(float min, float max)
        {
            if (!(max > min)) return new[] { min };
            float step = (max - min) / 4f;
            var list = new System.Collections.Generic.List<float>(6)
            {
                min, min + step, min + 2f * step, min + 3f * step, max
            };
            if (min < 0f && max > 0f && !list.Exists(v => Mathf.Abs(v) < 1e-4f)) list.Add(0f);
            list.Sort();
            // Exact quarters: min + k*step can drift by an ulp; a quarter that is a whole number is that number.
            for (int i = 0; i < list.Count; i++)
            {
                float r = Mathf.Round(list[i]);
                if (Mathf.Abs(list[i] - r) < 1e-4f) list[i] = r;
            }
            return list.ToArray();
        }

        /// <summary>The step a mode rounds to, or 0 for Off and Ticks.</summary>
        public static float StepOf(SnapMode mode)
        {
            switch (mode)
            {
                case SnapMode.Every1: return 1f;
                case SnapMode.Every5: return 5f;
                case SnapMode.Every10: return 10f;
                case SnapMode.Every25: return 25f;
                default: return 0f;
            }
        }

        /// <summary>
        /// The value a dragged slider writes. <paramref name="value"/> is what the slider gave (already inside
        /// min..max), <paramref name="mode"/> the snapping in effect for this drag.
        /// </summary>
        public static float Apply(float value, float min, float max, SnapMode mode)
        {
            if (float.IsNaN(value)) return min;
            if (max > min)
            {
                value = Mathf.Clamp(value, min, max);
                float range = max - min;
                if (max - value <= range * EndReach) return max;
                if (value - min <= range * EndReach) return min;
            }

            switch (mode)
            {
                case SnapMode.Ticks:
                    {
                        float best = value, bestDistance = TickReach + 1e-5f;
                        foreach (float t in Ticks(min, max))
                        {
                            float d = Mathf.Abs(value - t);
                            if (d <= bestDistance) { best = t; bestDistance = d; }
                        }
                        return best;
                    }
                case SnapMode.Every1:
                case SnapMode.Every5:
                case SnapMode.Every10:
                case SnapMode.Every25:
                    {
                        float step = StepOf(mode);
                        float snapped = (float)(Math.Round(value / (double)step, MidpointRounding.AwayFromZero) * step);
                        if (max > min) snapped = Mathf.Clamp(snapped, min, max);
                        return snapped;
                    }
                default:
                    return value;
            }
        }

        /// <summary>The mode a drag uses: holding Ctrl (Cmd on a Mac) turns snapping off when on, and Ticks on when off.</summary>
        public static SnapMode Effective(SnapMode chosen, bool actionKeyHeld)
        {
            if (!actionKeyHeld) return chosen;
            return chosen == SnapMode.Off ? SnapMode.Ticks : SnapMode.Off;
        }
    }
}
