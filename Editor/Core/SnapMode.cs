namespace BaviShapeSliders
{
    /// <summary>
    /// How a dragged slider snaps. Stored as its number in EditorPrefs (a preference, not project data): never
    /// renumber, only add.
    /// </summary>
    public enum SnapMode
    {
        /// <summary>No snapping: the slider takes the mouse's value.</summary>
        Off = 0,
        /// <summary>Snaps to the tick marks (the ends, the quarters and 0) when within a few units, as the Mesh Editor's slider.</summary>
        Ticks = 1,
        /// <summary>Whole numbers.</summary>
        Every1 = 2,
        /// <summary>Multiples of 5.</summary>
        Every5 = 3,
        /// <summary>Multiples of 10.</summary>
        Every10 = 4,
        /// <summary>Multiples of 25.</summary>
        Every25 = 5,
        /// <summary>
        /// Snaps to 0 and 100 (and -100, and the range's ends) when within a few units: none and full, the values a
        /// shape is most often set to. The default since 1.0.1 (the owner: the most useful setting, beside 5 or 10).
        /// </summary>
        ZeroAndFull = 6,
    }
}
