using UnityEditor;
using UnityEngine;

namespace BaviShapeSliders
{
    /// <summary>
    /// The drawing pieces of the window, in Bavi-Geometry Tools' look (its page 37: cards with a header bar, box
    /// captions on a lighter strip, rules between rows, color only for state, gray only for counts). This package
    /// installs on its own, so it keeps its own copy of the few pieces it needs, with the same numbers.
    /// </summary>
    internal static class SliderGui
    {
        public const float RowHeight = 20f;
        public const float HeaderHeight = 22f;
        public const float CaptionHeight = 20f;
        public const float LineHeight = 18f;
        public const float FieldWidth = 56f;
        public const float MenuWidth = 18f;
        public const float SwitchWidth = 46f;
        public const float Indent = 12f;

        static bool Pro => EditorGUIUtility.isProSkin;

        public static Color FrameBorder => Pro ? new Color(0.10f, 0.10f, 0.10f) : new Color(0.60f, 0.60f, 0.60f);
        public static Color CardHeaderFill => Pro ? new Color(0.335f, 0.335f, 0.335f) : new Color(0.88f, 0.88f, 0.88f);
        public static Color CardHeaderLight => Pro ? new Color(0.40f, 0.40f, 0.40f) : new Color(0.96f, 0.96f, 0.96f);
        public static Color CardBodyFill => Pro ? new Color(0.27f, 0.27f, 0.27f) : new Color(0.82f, 0.82f, 0.82f);
        public static Color CaptionFill => Pro ? new Color(0.30f, 0.30f, 0.30f) : new Color(0.86f, 0.86f, 0.86f);
        public static Color ListFill => Pro ? new Color(0.215f, 0.215f, 0.215f) : new Color(0.87f, 0.87f, 0.87f);
        public static Color RowRule => Pro ? new Color(1f, 1f, 1f, 0.085f) : new Color(0f, 0f, 0f, 0.10f);
        public static Color RowSeparator => Pro ? new Color(1f, 1f, 1f, 0.035f) : new Color(0f, 0f, 0f, 0.05f);
        public static Color ToggleOnTint => Pro ? new Color(0.55f, 0.72f, 1f) : new Color(0.62f, 0.78f, 1f);
        public static Color WarningText => Pro ? new Color(0.96f, 0.76f, 0.30f) : new Color(0.60f, 0.40f, 0.00f);
        public static Color WarningFill => Pro ? new Color(0.96f, 0.76f, 0.30f, 0.10f) : new Color(0.85f, 0.60f, 0.10f, 0.16f);
        public static Color DimText => Pro ? new Color(0.62f, 0.62f, 0.62f) : new Color(0.40f, 0.40f, 0.40f);
        public static Color TitleText => Pro ? new Color(0.86f, 0.86f, 0.86f) : new Color(0.10f, 0.10f, 0.10f);
        public static Color TickColor => Pro ? new Color(1f, 1f, 1f, 0.18f) : new Color(0f, 0f, 0f, 0.2f);

        static GUIStyle _cardTitle, _caption, _rowName, _dimMini, _dimMiniRight, _warningMini, _pill, _pillOff, _status,
            _headingTitle, _warningStrip, _sectionTitle;

        public static GUIStyle CardTitleStyle => _cardTitle ??= new GUIStyle(EditorStyles.boldLabel)
        {
            fontSize = 13, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip, padding = new RectOffset(0, 0, 0, 0),
            normal = { textColor = TitleText }, hover = { textColor = TitleText },
        };

        public static GUIStyle CaptionStyle => _caption ??= new GUIStyle(EditorStyles.boldLabel)
        {
            fontSize = 11, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip, padding = new RectOffset(0, 0, 0, 0)
        };

        /// <summary>A category heading in the list: the box caption's 11 px bold.</summary>
        public static GUIStyle HeadingTitleStyle => _headingTitle ??= new GUIStyle(CaptionStyle);

        /// <summary>A mesh's section in the list (several meshes listed apart): the setting size, bold.</summary>
        public static GUIStyle SectionTitleStyle => _sectionTitle ??= new GUIStyle(EditorStyles.boldLabel)
        {
            fontSize = 12, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip, padding = new RectOffset(0, 0, 0, 0),
            normal = { textColor = TitleText }
        };

        public static GUIStyle RowNameStyle => _rowName ??= new GUIStyle(EditorStyles.label)
        {
            alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip, padding = new RectOffset(2, 2, 0, 0)
        };

        public static GUIStyle DimMiniStyle => _dimMini ??= new GUIStyle(EditorStyles.miniLabel)
        {
            alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip, normal = { textColor = DimText }
        };

        public static GUIStyle DimMiniRightStyle => _dimMiniRight ??= new GUIStyle(EditorStyles.miniLabel)
        {
            alignment = TextAnchor.MiddleRight, clipping = TextClipping.Clip, normal = { textColor = DimText }
        };

        public static GUIStyle WarningMiniStyle => _warningMini ??= new GUIStyle(EditorStyles.miniLabel)
        {
            alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip, normal = { textColor = WarningText }
        };

        public static GUIStyle StatusStyle => _status ??= new GUIStyle(EditorStyles.label)
        {
            alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip, normal = { textColor = DimText }
        };

        static GUIStyle WarningStripStyle => _warningStrip ??= new GUIStyle(EditorStyles.miniLabel)
        {
            wordWrap = true, padding = new RectOffset(24, 6, 3, 3), normal = { textColor = WarningText }
        };

        public static GUIStyle PillStyle => _pill ??= new GUIStyle(EditorStyles.miniButton)
        {
            alignment = TextAnchor.MiddleCenter, fixedHeight = 0, margin = new RectOffset(0, 0, 0, 0)
        };

        static GUIStyle PillOffStyle => _pillOff ??= new GUIStyle(PillStyle)
        {
            normal = { textColor = DimText }, hover = { textColor = DimText }
        };

        public static Rect Middle(Rect r, float height) => new Rect(r.x, r.y + Mathf.Round((r.height - height) * 0.5f), r.width, height);

        public static void Fill(Rect r, Color c)
        {
            if (Event.current.type == EventType.Repaint) EditorGUI.DrawRect(r, c);
        }

        public static void Frame(Rect r)
        {
            if (Event.current.type != EventType.Repaint) return;
            EditorGUI.DrawRect(new Rect(r.x, r.y, r.width, 1f), FrameBorder);
            EditorGUI.DrawRect(new Rect(r.x, r.yMax - 1f, r.width, 1f), FrameBorder);
            EditorGUI.DrawRect(new Rect(r.x, r.y, 1f, r.height), FrameBorder);
            EditorGUI.DrawRect(new Rect(r.xMax - 1f, r.y, 1f, r.height), FrameBorder);
        }

        /// <summary>A card's header bar: its fill, a light line along the top, a rule under it.</summary>
        public static void HeaderBar(Rect r)
        {
            if (Event.current.type != EventType.Repaint) return;
            EditorGUI.DrawRect(r, CardHeaderFill);
            EditorGUI.DrawRect(new Rect(r.x, r.y, r.width, 1f), CardHeaderLight);
            EditorGUI.DrawRect(new Rect(r.x, r.yMax - 1f, r.width, 1f), FrameBorder);
        }

        /// <summary>The faint rule above a settings row that follows another row.</summary>
        public static void RowRuleAbove(Rect r)
        {
            if (Event.current.type == EventType.Repaint) EditorGUI.DrawRect(new Rect(r.x, r.y, r.width, 1f), RowRule);
        }

        /// <summary>An On/Off switch, blue while on.</summary>
        public static bool Switch(Rect r, bool on, string tooltip)
        {
            Rect box = Middle(new Rect(r.x, r.y, Mathf.Min(r.width, SwitchWidth), r.height), LineHeight);
            Color bg = GUI.backgroundColor;
            if (on) GUI.backgroundColor = ToggleOnTint;
            bool result = GUI.Toggle(box, on, new GUIContent(on ? "On" : "Off", tooltip), on ? PillStyle : PillOffStyle);
            GUI.backgroundColor = bg;
            return result;
        }

        /// <summary>A toggle button, blue while on (a filter such as Non-Zero).</summary>
        public static bool ToggleButton(Rect r, bool on, GUIContent content) => ToggleButton(r, on, content, PillStyle);

        public static bool ToggleButton(Rect r, bool on, GUIContent content, GUIStyle style)
        {
            Color bg = GUI.backgroundColor;
            if (on) GUI.backgroundColor = ToggleOnTint;
            bool result = GUI.Toggle(Middle(r, LineHeight), on, content, style);
            GUI.backgroundColor = bg;
            return result;
        }

        /// <summary>The Sync by name row while on: a faint blue (color for state, as the switches' blue).</summary>
        public static Color SyncOnFill => Pro ? new Color(0.35f, 0.55f, 0.95f, 0.16f) : new Color(0.25f, 0.45f, 0.90f, 0.14f);

        /// <summary>The Sync by name row while off: a faint gray, the label dimmed.</summary>
        public static Color SyncOffFill => Pro ? new Color(0f, 0f, 0f, 0.14f) : new Color(0f, 0f, 0f, 0.07f);

        static GUIStyle _dimLabel;
        public static GUIStyle DimLabelStyle => _dimLabel ??= new GUIStyle(EditorStyles.label) { normal = { textColor = DimText } };

        /// <summary>
        /// A category heading's fill: barely apart from the list, so a heading reads as a quiet band. It was the box
        /// caption's gray, which stood out more than anything else in the panel (the owner, 2026-11-29).
        /// </summary>
        public static Color HeadingFill => Pro ? new Color(1f, 1f, 1f, 0.03f) : new Color(0f, 0f, 0f, 0.035f);

        /// <summary>A mesh's section heading (several meshes listed apart): one step stronger than a category's.</summary>
        public static Color SectionFill => Pro ? new Color(1f, 1f, 1f, 0.065f) : new Color(0f, 0f, 0f, 0.07f);

        /// <summary>The dark line along the top of every heading, so headings one under another stay apart.</summary>
        public static Color HeadingRule => Pro ? new Color(0f, 0f, 0f, 0.38f) : new Color(0f, 0f, 0f, 0.16f);

        /// <summary>A heading's band: its fill and the dark line along its top.</summary>
        public static void HeadingBand(Rect r, Color fill)
        {
            if (Event.current.type != EventType.Repaint) return;
            EditorGUI.DrawRect(r, fill);
            EditorGUI.DrawRect(new Rect(r.x, r.y, r.width, 1f), HeadingRule);
        }

        /// <summary>
        /// The foot of a list with more rows below: a soft shadow along the bottom edge, with a small arrow down in the
        /// middle. <paramref name="r"/> is the list's visible area.
        /// </summary>
        public static void MoreBelow(Rect r)
        {
            if (Event.current.type != EventType.Repaint) return;
            const int shade = 8;
            var c = new Color(0f, 0f, 0f, 0f);
            float most = Pro ? 0.32f : 0.12f;
            for (int i = 0; i < shade; i++)
            {
                float t = (i + 1) / (float)shade;
                c.a = most * t * t;
                EditorGUI.DrawRect(new Rect(r.x, r.yMax - shade + i, r.width, 1f), c);
            }
            // In the last row's bottom margin, under its slider's track and thumb.
            float cx = Mathf.Round(r.center.x), y = r.yMax - 5f;
            for (int k = 0; k < 4; k++) EditorGUI.DrawRect(new Rect(cx - 3f + k, y + k, 7f - 2f * k, 1f), TitleText);
        }

        /// <summary>Every other row a shade lighter, so a long list reads across (off by default since 1.0.1).</summary>
        public static Color AlternateRow => Pro ? new Color(1f, 1f, 1f, 0.028f) : new Color(0f, 0f, 0f, 0.035f);

        /// <summary>A value Unity or VRChat will not use (outside 0 to 100): the number field takes this tint.</summary>
        public static Color OutsideRangeTint => Pro ? new Color(1f, 0.82f, 0.45f) : new Color(1f, 0.85f, 0.55f);

        static readonly Color[] MeshPalette =
        {
            new Color(0.36f, 0.62f, 0.95f), new Color(0.95f, 0.60f, 0.30f), new Color(0.45f, 0.80f, 0.45f),
            new Color(0.85f, 0.45f, 0.75f), new Color(0.95f, 0.85f, 0.35f), new Color(0.40f, 0.80f, 0.85f),
            new Color(0.80f, 0.40f, 0.40f), new Color(0.65f, 0.55f, 0.90f),
        };

        /// <summary>
        /// A mesh's color when several meshes are selected (the owner asked for meshes told apart by color; Bavi-Geometry's
        /// rule 11 allows color that names a thing when every color is named, here by the section heading it marks).
        /// </summary>
        public static Color MeshColor(int index) => MeshPalette[((index % MeshPalette.Length) + MeshPalette.Length) % MeshPalette.Length];

        static GUIContent _menuIcon;
        public static GUIContent MenuIcon => _menuIcon ??= EditorGUIUtility.TrIconContent("_Menu", "More actions");

        static GUIStyle _iconButton;
        static GUIStyle IconButtonStyle => _iconButton ??= new GUIStyle(EditorStyles.iconButton) { alignment = TextAnchor.MiddleCenter };

        public static bool MenuButton(Rect r, string tooltip)
        {
            var content = new GUIContent(MenuIcon.image, tooltip);
            return GUI.Button(Middle(new Rect(r.x + (r.width - 16f) * 0.5f, r.y, 16f, r.height), 16f), content, IconButtonStyle);
        }

        /// <summary>A pull-down button that names its choice ("Snap: Ticks"). True when pressed: the caller shows the menu.</summary>
        public static bool PullDown(Rect r, string text, string tooltip) =>
            EditorGUI.DropdownButton(Middle(r, LineHeight), new GUIContent(text, tooltip), FocusType.Passive, EditorStyles.popup);

        public static float Width(GUIStyle style, string text) => Mathf.Ceil(style.CalcSize(new GUIContent(text)).x);

        /// <summary>A tinted strip with the warning icon and wrapped text; returns its height for the given width.</summary>
        public static float WarningStripHeight(string text, float width) =>
            Mathf.Max(RowHeight, WarningStripStyle.CalcHeight(new GUIContent(text), width));

        public static void WarningStrip(Rect r, string text)
        {
            Fill(r, WarningFill);
            var icon = EditorGUIUtility.IconContent("console.warnicon.sml");
            if (icon?.image != null) GUI.DrawTexture(new Rect(r.x + 4f, r.y + 2f, 16f, 16f), icon.image, ScaleMode.ScaleToFit);
            GUI.Label(r, text, WarningStripStyle);
        }

        public static string Ellipsize(string text, GUIStyle style, float width)
        {
            if (string.IsNullOrEmpty(text) || width <= 0f) return string.Empty;
            if (style.CalcSize(new GUIContent(text)).x <= width) return text;
            int lo = 0, hi = text.Length;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (style.CalcSize(new GUIContent(text.Substring(0, mid) + "…")).x <= width) lo = mid; else hi = mid - 1;
            }
            return lo > 0 ? text.Substring(0, lo) + "…" : "…";
        }

        /// <summary>
        /// The Mesh Editor's slider: tick marks where the snapping lands (Ticks: the ends, the quarters and 0; 0 and 100:
        /// the ends, 0 and ±100; none for Off and the steps), taller at the ends, 0 and ±100, drawn under Unity's
        /// horizontal slider. Returns the slider's raw value; the caller snaps it.
        /// </summary>
        public static float TickSlider(Rect r, float value, float min, float max, SnapMode snap)
        {
            if (Event.current.type == EventType.Repaint && max > min)
            {
                const float thumbHalf = 6f;
                float left = r.x + thumbHalf, width = r.width - thumbHalf * 2f;
                foreach (float t in ShapeSnap.Ticks(min, max, snap))
                {
                    float x = Mathf.Round(left + (t - min) / (max - min) * width);
                    bool major = ShapeSnap.IsMajorTick(t, min, max, snap);
                    float h = major ? 8f : 4f;
                    EditorGUI.DrawRect(new Rect(x, r.center.y - h * 0.5f, 1f, h), TickColor);
                }
            }
            return GUI.HorizontalSlider(r, Mathf.Clamp(value, min, max), min, max);
        }
    }
}
