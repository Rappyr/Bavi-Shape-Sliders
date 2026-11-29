using UnityEditor;
using UnityEngine;

namespace BaviShapeSliders
{
    /// <summary>
    /// The Skinned Mesh Renderer's inspector with the shape panel where Unity's BlendShapes list is. Everything else is
    /// Unity's own inspector (<see cref="UnityRendererInspector"/>). Turned off (the panel's ⋮, or the component's ⋮),
    /// it draws Unity's inspector unchanged, so a tool that patches Unity's BlendShapes list works as before.
    /// </summary>
    [CustomEditor(typeof(SkinnedMeshRenderer))]
    [CanEditMultipleObjects]
    public sealed class SkinnedMeshRendererShapesEditor : Editor
    {
        UnityRendererInspector _unity;
        ShapePanel _panel;
        static bool _toldNotInPlace;

        void OnEnable()
        {
            _unity = UnityRendererInspector.Create(targets);
            _panel = new ShapePanel(this);
        }

        void OnDisable()
        {
            _unity?.Dispose();
            _unity = null;
            _panel?.Dispose();
        }

        public override void OnInspectorGUI()
        {
            if (_unity == null)
            {
                // No Unity editor to draw (not expected): the panel over Unity's default fields.
                _panel.Draw(serializedObject.FindProperty(ShapeWriter.WeightsProperty));
                DrawDefaultInspector();
                return;
            }
            if (!SliderPrefs.PanelOn)
            {
                _unity.DrawAll();
                return;
            }
            if (_unity.InPlace)
            {
                _unity.DrawBefore();
                _panel.Draw(_unity.Weights);
                _unity.DrawAfter();
                return;
            }
            if (!_toldNotInPlace)
            {
                _toldNotInPlace = true;
                Debug.Log(MenuPaths.LogPrefix + "This Unity's renderer inspector could not be read (" + UnityRendererInspector.Missing +
                          "), so the shape panel is drawn above it.");
            }
            _panel.Draw(null);
            _unity.DrawAll();
        }

        void OnSceneGUI() => _unity?.OnSceneGUI();

        /// <summary>Repaints while the Animation window previews, so the sliders follow the clip.</summary>
        public override bool RequiresConstantRepaint() => AnimationMode.InAnimationMode();

        // ── The component's ⋮: Default Unity List or Bavi Shape Sliders; the one shown now is grayed ──

        [MenuItem(MenuPaths.DefaultUnityList)]
        static void ShowDefaultUnityList() => SliderPrefs.PanelOn = false;

        [MenuItem(MenuPaths.DefaultUnityList, true)]
        internal static bool DefaultUnityListEnabled() => SliderPrefs.PanelOn;

        [MenuItem(MenuPaths.Panel)]
        static void ShowPanel() => SliderPrefs.PanelOn = true;

        [MenuItem(MenuPaths.Panel, true)]
        internal static bool PanelEnabled() => !SliderPrefs.PanelOn;
    }
}
