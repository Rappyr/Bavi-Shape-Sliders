using UnityEditor;
using UnityEngine;

namespace BaviShapeSliders
{
    /// <summary>
    /// ⚙ Settings, beside the search: how the sliders move, how the list is put in categories, and how it looks.
    /// Each setting is remembered on this machine.
    /// </summary>
    internal sealed class SettingsPopup : PopupWindowContent
    {
        const float Width = 320f, Row = 20f, Pad = 8f;
        readonly ShapePanel _panel;

        public SettingsPopup(ShapePanel panel) { _panel = panel; }

        static readonly GUIContent SnapLabel = new GUIContent("Snap",
            "What a dragged slider snaps to; 0 and 100 also snaps to -100 and the range's ends. Hold Ctrl while dragging to turn snapping off (or on, when it is off).");
        static readonly GUIContent RangeLabel = new GUIContent("Range",
            "The sliders' ends. The number field takes any value; a shape whose frames reach further reaches them too.");
        static readonly GUIContent SeparatorsLabel = new GUIContent("Separator shapes",
            "The creator's separator shapes, such as \"===== Eye =====\", head the categories under them.");
        static readonly GUIContent VrcLabel = new GUIContent("VRC shapes",
            "VRChat's shapes (names that start with \"vrc.\") get a VRC category.");
        static readonly GUIContent FoldedLabel = new GUIContent("Long lists start folded",
            "A list of over 60 shapes with categories opens with them closed.");
        static readonly GUIContent ShadingLabel = new GUIContent("Row shading", "Every other row a shade lighter.");
        static readonly GUIContent MeshColorsLabel = new GUIContent("Mesh colors",
            "With several meshes selected, each mesh's rows show its color.");

        static readonly GUIContent MaLabel = new GUIContent("Leave MA-synced shapes",
            "Shapes Modular Avatar's Blendshape Sync copies from another mesh are not changed here, since it copies them " +
            "again on its next tick. Off: they are changed like any other shape.");

        // Shown in this order; stored as the mode's own number (SnapMode), which never changes.
        static readonly SnapMode[] SnapOrder =
        {
            SnapMode.Off, SnapMode.ZeroAndFull, SnapMode.Ticks, SnapMode.Every1, SnapMode.Every5, SnapMode.Every10, SnapMode.Every25,
        };
        static readonly string[] SnapNames = { "Off", "0 and 100", "Ticks (Ends, Quarters and 0)", "Every 1", "Every 5", "Every 10", "Every 25" };

        public override Vector2 GetWindowSize() => new Vector2(Width, Pad + 4 * 22f + 8 * Row + Pad + 6f);

        public override void OnGUI(Rect rect)
        {
            float y = rect.y + Pad;
            float x = rect.x + Pad, w = rect.width - Pad * 2f;
            float labelWidth = 172f;

            y = Heading(x, y, w, "Slider");
            Rect c = Line(x, ref y, w, labelWidth, SnapLabel);
            int shown = System.Array.IndexOf(SnapOrder, SliderPrefs.Snap);
            int snap = EditorGUI.Popup(c, shown, SnapNames);
            if (snap != shown && snap >= 0) { SliderPrefs.Snap = SnapOrder[snap]; _panel.SettingsChanged(); }
            c = Line(x, ref y, w, labelWidth, RangeLabel);
            int range = EditorGUI.Popup(c, SliderPrefs.Range, SliderRange.Labels);
            if (range != SliderPrefs.Range) { SliderPrefs.Range = range; _panel.SettingsChanged(); }

            y = Heading(x, y + 2f, w, "Categories");
            if (Toggle(x, ref y, w, labelWidth, SeparatorsLabel, SliderPrefs.SeparatorCategories, out bool v)) { SliderPrefs.SeparatorCategories = v; _panel.SettingsChanged(); }
            if (Toggle(x, ref y, w, labelWidth, VrcLabel, SliderPrefs.VrcCategory, out v)) { SliderPrefs.VrcCategory = v; _panel.SettingsChanged(); }
            if (Toggle(x, ref y, w, labelWidth, FoldedLabel, SliderPrefs.StartFolded, out v)) { SliderPrefs.StartFolded = v; _panel.SettingsChanged(); }

            y = Heading(x, y + 2f, w, "List");
            if (Toggle(x, ref y, w, labelWidth, ShadingLabel, SliderPrefs.RowShading, out v)) { SliderPrefs.RowShading = v; _panel.SettingsChanged(); }
            if (Toggle(x, ref y, w, labelWidth, MeshColorsLabel, SliderPrefs.MeshColors, out v)) { SliderPrefs.MeshColors = v; _panel.SettingsChanged(); }

            y = Heading(x, y + 2f, w, "Modular Avatar");
            if (Toggle(x, ref y, w, labelWidth, MaLabel, SliderPrefs.LeaveMaSyncedShapes, out v)) { SliderPrefs.LeaveMaSyncedShapes = v; _panel.SettingsChanged(); }
        }

        static float Heading(float x, float y, float w, string text)
        {
            GUI.Label(new Rect(x, y, w, 20f), text, EditorStyles.boldLabel);
            return y + 22f;
        }

        static Rect Line(float x, ref float y, float w, float labelWidth, GUIContent label)
        {
            GUI.Label(new Rect(x + 8f, y, labelWidth - 8f, Row), label);
            Rect control = new Rect(x + labelWidth, y + 1f, w - labelWidth, Row - 2f);
            y += Row;
            return control;
        }

        static bool Toggle(float x, ref float y, float w, float labelWidth, GUIContent label, bool value, out bool now)
        {
            Rect c = Line(x, ref y, w, labelWidth, label);
            now = EditorGUI.Toggle(new Rect(c.x, c.y, 16f, c.height), value);
            return now != value;
        }
    }
}
