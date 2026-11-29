using UnityEngine;

namespace BaviShapeSliders
{
    /// <summary>
    /// The sliders' range, as the Mesh Editor offers it: 0 to 100, -100 to 100, 0 to 200, -200 to 200. Stored as
    /// its index in EditorPrefs (a preference): never reorder, only add. The number field takes any value
    /// whatever the range; a shape whose own frames reach further gets a slider that reaches them too.
    /// </summary>
    public static class SliderRange
    {
        public static readonly string[] Labels = { "0 to 100", "-100 to 100", "0 to 200", "-200 to 200" };
        static readonly float[] Mins = { 0f, -100f, 0f, -200f };
        static readonly float[] Maxs = { 100f, 100f, 200f, 200f };

        public static int Count => Labels.Length;

        public static int Clamp(int index) => Mathf.Clamp(index, 0, Labels.Length - 1);

        public static float Min(int index) => Mins[Clamp(index)];
        public static float Max(int index) => Maxs[Clamp(index)];

        /// <summary>The slider's ends for one shape: the chosen range, widened to the shape's own frame weights.</summary>
        public static void ForShape(int index, float frameMin, float frameMax, out float min, out float max)
        {
            min = Mathf.Min(Min(index), frameMin);
            max = Mathf.Max(Max(index), frameMax);
        }

        /// <summary>Whether a value is outside 0..100, where Unity's legacy clamp (when on) would cut it.</summary>
        public static bool OutsideLegacyRange(float value) => value < 0f || value > 100f;
    }
}
