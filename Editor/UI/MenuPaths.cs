namespace BaviShapeSliders
{
    /// <summary>
    /// Every menu path the package adds, in one place. The package has no window: the panel is in the Skinned Mesh
    /// Renderer's inspector, where Unity's BlendShapes list is.
    ///
    /// | Path | Does |
    /// |---|---|
    /// | (Skinned Mesh Renderer ⋮) ▸ Shape Sliders ▸ Default Unity List | Shows Unity's own BlendShapes list (grayed while it is shown; also in the panel's ⋮) |
    /// | (Skinned Mesh Renderer ⋮) ▸ Shape Sliders ▸ Bavi Shape Sliders | Shows the panel again (grayed while it is shown) |
    ///
    /// Two items, each named by what it shows, not one ticked switch: a tick set by code on a component's ⋮ item did
    /// not show in the owner's editor, so "Default Unity List" read as off while Unity's list was on (2026-11-29).
    /// </summary>
    internal static class MenuPaths
    {
        public const string Context = "CONTEXT/SkinnedMeshRenderer/Shape Sliders/";
        public const string DefaultUnityListLabel = "Default Unity List";
        public const string PanelLabel = "Bavi Shape Sliders";
        public const string DefaultUnityList = Context + DefaultUnityListLabel;
        public const string Panel = Context + PanelLabel;
        public const string LogPrefix = "[Shape Sliders] ";
    }
}
