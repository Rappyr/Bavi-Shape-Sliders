using System;
using UnityEngine;

namespace BaviShapeSliders
{
    /// <summary>
    /// The slider's snapping, as plain math. Ticks are the Mesh Editor's: the two ends, the quarters of the range, and
    /// 0 when it is inside the range. 0 and 100 (the default) are the ends, 0 and ±100. A dragged value within
    /// <see cref="TickReach"/> of one lands on it.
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

        /// <summary>
        /// The values a snapping mode lands on, ascending: Ticks' (<see cref="Ticks(float, float)"/>), or for
        /// ZeroAndFull the range's ends and whichever of -100, 0 and 100 are inside it. Empty for the other modes.
        /// </summary>
        public static float[] Ticks(float min, float max, SnapMode mode)
        {
            if (mode == SnapMode.Ticks) return Ticks(min, max);
            if (mode != SnapMode.ZeroAndFull) return new float[0];
            if (!(max > min)) return new[] { min };
            var list = new System.Collections.Generic.List<float>(5) { min };
            foreach (float v in new[] { -100f, 0f, 100f }) if (v > min && v < max) list.Add(v);
            list.Add(max);
            return list.ToArray();
        }

        /// <summary>
        /// Whether a tick is drawn long: an end of the range or 0 (as in 1.0.0), and for 0 and 100 every tick it has
        /// (each is an end, 0 or full).
        /// </summary>
        public static bool IsMajorTick(float t, float min, float max, SnapMode mode) =>
            mode == SnapMode.ZeroAndFull ||
            Mathf.Approximately(t, min) || Mathf.Approximately(t, max) || Mathf.Approximately(t, 0f);

        /// <summary>The step a mode rounds to, or 0 for Off, Ticks and ZeroAndFull.</summary>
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
                case SnapMode.ZeroAndFull:
                    {
                        float best = value, bestDistance = TickReach + 1e-5f;
                        foreach (float t in Ticks(min, max, mode))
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

        /// <summary>The mode a new user starts with.</summary>
        public const SnapMode Default = SnapMode.ZeroAndFull;

        /// <summary>
        /// The mode a drag uses: holding Ctrl (Cmd on a Mac) turns snapping off when on, and on (the default mode) when
        /// off.
        /// </summary>
        public static SnapMode Effective(SnapMode chosen, bool actionKeyHeld)
        {
            if (!actionKeyHeld) return chosen;
            return chosen == SnapMode.Off ? Default : SnapMode.Off;
        }
    }
}
