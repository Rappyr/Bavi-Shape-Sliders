using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BaviShapeSliders
{
    /// <summary>
    /// The clip icon on a category's heading and on a shape left out: saved in clips (filled), some of them (an outline),
    /// left out (crossed). Unity's clip icon in the list's gray, drawn here at the screen's pixel size: color in this list
    /// is for state only.
    /// </summary>
    internal static class ClipStateIcon
    {
        internal enum State { Saved, Some, LeftOut }

        internal const float Width = 20f;
        static readonly Dictionary<int, Texture2D> Textures = new Dictionary<int, Texture2D>();
        static GUIStyle _style;
        static GUIStyle Style => _style ??= new GUIStyle(EditorStyles.iconButton) { alignment = TextAnchor.MiddleCenter, imagePosition = ImagePosition.ImageOnly };

        static ClipStateIcon()
        {
            AssemblyReloadEvents.beforeAssemblyReload += () =>
            {
                foreach (var t in Textures.Values) if (t != null) Object.DestroyImmediate(t);
                Textures.Clear();
            };
        }

        static readonly int Hint = "BaviShapeSliders.ClipStateIcon".GetHashCode();

        /// <summary>
        /// Takes the icon's control id on a row that shows none. Every row takes one, so an icon that appears or goes does
        /// not move the ids of the fields below it: a number being typed there would land on another shape.
        /// </summary>
        internal static void Reserve() => GUIUtility.GetControlID(Hint, FocusType.Passive);

        /// <summary>True on a left click. A right-click goes on to the row (Unity's Copy, Paste, Revert menu).</summary>
        internal static bool Button(Rect r, State state, string tooltip)
        {
            Rect at = SliderGui.Middle(new Rect(r.x + (r.width - 18f) * 0.5f, r.y, 18f, r.height), 18f);
            int id = GUIUtility.GetControlID(Hint, FocusType.Passive);
            Event e = Event.current;
            bool pressed = false;
            switch (e.GetTypeForControl(id))
            {
                case EventType.MouseDown:
                    if (e.button != 0 || !at.Contains(e.mousePosition)) break;
                    GUIUtility.hotControl = id;
                    e.Use();
                    break;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl == id) e.Use();
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl != id) break;
                    GUIUtility.hotControl = 0;
                    pressed = at.Contains(e.mousePosition);
                    e.Use();
                    break;
            }
            if (e.type == EventType.Repaint)
            {
                Style.Draw(at, new GUIContent(string.Empty, tooltip), id, false, at.Contains(e.mousePosition));
                Color was = GUI.color;
                GUI.color = was * (EditorGUIUtility.isProSkin ? new Color(0.88f, 0.88f, 0.88f) : new Color(0.20f, 0.20f, 0.20f));
                GUI.DrawTexture(new Rect(at.x + 1f, at.y + 1f, 16f, 16f), Texture(state));
                GUI.color = was;
            }
            if (pressed) GUI.changed = true;
            return pressed;
        }

        internal static Texture2D Texture(State state)
        {
            int size = Mathf.Max(16, Mathf.RoundToInt(16f * EditorGUIUtility.pixelsPerPoint));
            int key = size * 4 + (int)state;
            if (Textures.TryGetValue(key, out var t) && t != null) return t;
            t = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear };
            var pixels = new Color[size * size];
            const int n = 4;   // samples along a pixel's side
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float a = 0f;
                    for (int s = 0; s < n * n; s++)
                        a += Alpha(state, new Vector2((x + (s % n + 0.5f) / n) * 16f / size, (y + (s / n + 0.5f) / n) * 16f / size));
                    pixels[(size - 1 - y) * size + x] = new Color(1f, 1f, 1f, a / (n * n));
                }
            t.SetPixels(pixels);
            t.Apply();
            Textures[key] = t;
            return t;
        }

        // The icon on a 16 by 16 grid, y down.
        static readonly Vector2 A = new Vector2(9.6f, 3.8f), B = new Vector2(14.2f, 12.2f), C = new Vector2(5.4f, 12.2f);

        static float Alpha(State state, Vector2 p)
        {
            if (state == State.LeftOut)
            {
                float slash = Distance(p, new Vector2(2.5f, 14f), new Vector2(13.5f, 2f));
                if (slash < 0.7f) return 1f;
                if (slash < 1.6f) return 0f;
            }
            float glyph = state == State.LeftOut ? 0.6f : 0.85f;
            float edge = Mathf.Min(Distance(p, A, B), Mathf.Min(Distance(p, B, C), Distance(p, C, A)));
            bool inside = Side(A, B, p) >= 0f && Side(B, C, p) >= 0f && Side(C, A, p) >= 0f;
            if (state == State.Some ? edge < 0.6f : inside) return glyph;
            float lines = Mathf.Min(Distance(p, new Vector2(4.4f, 6f), new Vector2(6.4f, 6f)),
                Mathf.Min(Distance(p, new Vector2(2.8f, 9f), new Vector2(4.9f, 9f)), Distance(p, new Vector2(1.3f, 12f), new Vector2(3.4f, 12f))));
            return lines < 0.6f ? glyph : 0f;
        }

        static float Side(Vector2 a, Vector2 b, Vector2 p) => (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);

        static float Distance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 d = b - a;
            return Vector2.Distance(p, a + d * Mathf.Clamp01(Vector2.Dot(p - a, d) / d.sqrMagnitude));
        }
    }
}
