namespace BaviShapeSliders
{
    /// <summary>
    /// Every menu path the package adds, in one place. The package has no window: the panel is in the Skinned Mesh
    /// Renderer's inspector, where Unity's BlendShapes list is.
    ///
    /// | Path | Does |
    /// |---|---|
    /// | (Skinned Mesh Renderer ⋮) ▸ ShapeList+ ▸ Default Unity List | Shows Unity's own BlendShapes list (grayed while it is shown; also in the panel's ⋮) |
    /// | (Skinned Mesh Renderer ⋮) ▸ ShapeList+ ▸ Bavi ShapeList+ | Shows the panel again (grayed while it is shown) |
    ///
    /// Two items, each named by what it shows, not one ticked switch: a tick set by code on a component's ⋮ item did
    /// not show in the owner's editor, so "Default Unity List" read as off while Unity's list was on (2026-11-29).
    ///
    /// The tool was Bavi Shape Sliders until 1.1.0 (the owner's rename, 2026-12-21). Only the shown name changed: the
    /// package id, the namespace and the preference keys keep the old one, so an update finds the user's settings.
    /// </summary>
    internal static class MenuPaths
    {
        public const string Context = "CONTEXT/SkinnedMeshRenderer/ShapeList+/";
        public const string DefaultUnityListLabel = "Default Unity List";
        public const string PanelLabel = "Bavi ShapeList+";
        public const string DefaultUnityList = Context + DefaultUnityListLabel;
        public const string Panel = Context + PanelLabel;
        public const string LogPrefix = "[ShapeList+] ";
    }
}
