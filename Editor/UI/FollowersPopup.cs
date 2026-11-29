using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BaviShapeSliders
{
    /// <summary>
    /// The "N meshes synced" pull-down: the avatar's other meshes in groups (the avatar's own, each outfit prefab, each
    /// child of the avatar; <see cref="MeshGroups"/>), every group closed at first. A group's tick sets all its meshes
    /// (a dash when only some are synced); open it to tick single meshes. A ticked mesh is synced: its same-named shapes take
    /// every change. Remembered on this machine per mesh; a group's open state for the editor session.
    /// </summary>
    internal sealed class FollowersPopup : PopupWindowContent
    {
        const float Row = 20f, Width = 340f, Title = 24f, Indent = 18f;
        const int MostRows = 14;
        readonly ShapePanel _panel;
        Vector2 _scroll;
        List<MeshGroups.Group> _groups;

        public FollowersPopup(ShapePanel panel) { _panel = panel; }

        List<MeshGroups.Group> Groups() => _groups ??= MeshGroups.Build(_panel.Root, _panel.OtherMeshes());

        static bool IsOpen(MeshGroups.Group g) => SessionState.GetBool("BaviShapeSliders.FollowGroup." + g.Key, false);
        static void SetOpen(MeshGroups.Group g, bool open) => SessionState.SetBool("BaviShapeSliders.FollowGroup." + g.Key, open);

        int LineCount()
        {
            int n = 0;
            foreach (var g in Groups()) n += 1 + (IsOpen(g) ? g.Meshes.Count : 0);
            return Mathf.Max(1, n);
        }

        public override Vector2 GetWindowSize() => new Vector2(Width, Mathf.Min(LineCount(), MostRows) * Row + Title + 2f);

        public override void OnGUI(Rect rect)
        {
            var groups = Groups();
            GUI.Label(new Rect(rect.x + 6f, rect.y + 2f, rect.width - 12f, 20f), "Synced meshes", EditorStyles.boldLabel);
            Rect area = new Rect(rect.x, rect.y + Title, rect.width, rect.height - Title);
            SliderGui.Fill(area, SliderGui.ListFill);
            int lines = LineCount();
            bool bar = lines > MostRows;
            Rect content = new Rect(0f, 0f, area.width - (bar ? 14f : 0f), lines * Row);
            _scroll = GUI.BeginScrollView(area, _scroll, content, false, bar);
            float y = 0f;
            if (groups.Count == 0)
                GUI.Label(new Rect(6f, 0f, content.width - 12f, Row), "No other mesh of this avatar has shapes.", SliderGui.DimMiniStyle);
            foreach (var g in groups)
            {
                bool open = IsOpen(g);
                DrawGroup(new Rect(0f, y, content.width, Row), g, open);
                y += Row;
                if (!open) continue;
                foreach (var r in g.Meshes)
                {
                    DrawMesh(new Rect(0f, y, content.width, Row), g, r);
                    y += Row;
                }
            }
            GUI.EndScrollView();
        }

        void DrawGroup(Rect row, MeshGroups.Group g, bool open)
        {
            SliderGui.Fill(row, SliderGui.CaptionFill);
            int following = 0, shared = 0;
            foreach (var r in g.Meshes)
            {
                if (!SliderPrefs.IsExcluded(r)) following++;
                if (_panel.SharedCount(r) > 0) shared++;
            }

            bool now = EditorGUI.Foldout(new Rect(row.x + 4f, row.y, 14f, row.height), open, GUIContent.none, true);
            if (now != open) SetOpen(g, now);

            EditorGUI.showMixedValue = following > 0 && following < g.Meshes.Count;
            EditorGUI.BeginChangeCheck();
            bool all = EditorGUI.Toggle(SliderGui.Middle(new Rect(row.x + 20f, row.y, 16f, row.height), 16f), following == g.Meshes.Count);
            EditorGUI.showMixedValue = false;
            if (EditorGUI.EndChangeCheck())
            {
                bool follow = following < g.Meshes.Count;   // a dash or empty: tick them all; all ticked: untick them all
                foreach (var r in g.Meshes) SliderPrefs.SetExcluded(r, !follow);
                _panel.FollowersChanged();
            }

            string kind = g.Kind == MeshGroups.Kind.Avatar ? "avatar" : g.Kind == MeshGroups.Kind.Prefab ? "prefab" : null;
            string count = g.Meshes.Count == 1 ? "1 mesh" : g.Meshes.Count + " meshes";
            if (following < g.Meshes.Count) count += ", " + (g.Meshes.Count - following) + " not synced";
            float countWidth = SliderGui.Width(SliderGui.DimMiniRightStyle, count) + 6f;
            float kindWidth = kind != null ? SliderGui.Width(EditorStyles.miniLabel, kind) + 10f : 0f;
            Rect title = new Rect(row.x + 40f, row.y, row.width - 40f - kindWidth - countWidth - 6f, row.height);
            GUI.Label(title, new GUIContent(SliderGui.Ellipsize(g.Title, EditorStyles.boldLabel, title.width),
                g.Title + "\n" + shared + " of these share shape names with the inspected mesh."), EditorStyles.boldLabel);
            if (kind != null)
                GUI.Label(new Rect(title.x + Mathf.Min(title.width, SliderGui.Width(EditorStyles.boldLabel, g.Title)) + 4f, row.y, kindWidth, row.height),
                    kind, SliderGui.DimMiniStyle);
            GUI.Label(new Rect(row.xMax - countWidth - 4f, row.y, countWidth, row.height), count, SliderGui.DimMiniRightStyle);
            if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && title.Contains(Event.current.mousePosition))
            {
                SetOpen(g, !open);
                Event.current.Use();
            }
        }

        void DrawMesh(Rect row, MeshGroups.Group g, SkinnedMeshRenderer r)
        {
            if (Event.current.type == EventType.Repaint)
                EditorGUI.DrawRect(new Rect(row.x, row.yMax - 1f, row.width, 1f), SliderGui.RowSeparator);
            float x = row.x + 20f + Indent;
            bool excluded = SliderPrefs.IsExcluded(r);
            EditorGUI.BeginChangeCheck();
            bool follows = GUI.Toggle(SliderGui.Middle(new Rect(x, row.y, 16f, row.height), 16f), !excluded,
                new GUIContent(string.Empty, "Ticked: synced. Its same-named shapes take every change."));
            if (EditorGUI.EndChangeCheck())
            {
                SliderPrefs.SetExcluded(r, !follows);
                _panel.FollowersChanged();
            }
            int shared = _panel.SharedCount(r);
            int driven = _panel.DrivenCount(r);
            string count = excluded ? "not synced" : shared == 1 ? "1 shared" : shared + " shared";
            const float countWidth = 64f;
            float badgeWidth = driven > 0 ? 58f : 0f;
            Rect name = new Rect(x + 20f, row.y, row.xMax - x - 20f - countWidth - badgeWidth - 6f, row.height);
            string path = g.Anchor != null && r.transform.IsChildOf(g.Anchor) && r.transform != g.Anchor
                ? AvatarScope.PathUnder(g.Anchor, r.transform) : r.name;
            string tip = AvatarScope.PathUnder(_panel.Root, r.transform) +
                         (r.gameObject.activeInHierarchy ? string.Empty : " (turned off in the scene; still synced)");
            GUI.Label(name, new GUIContent(SliderGui.Ellipsize(path, SliderGui.RowNameStyle, name.width), tip), SliderGui.RowNameStyle);
            if (badgeWidth > 0f)
                GUI.Label(new Rect(name.xMax, row.y, badgeWidth, row.height), new GUIContent("MA Sync",
                    "Modular Avatar's Blendshape Sync drives " + driven + " of this mesh's shapes; those are left to it."),
                    SliderGui.DimMiniStyle);
            GUI.Label(new Rect(row.xMax - countWidth - 4f, row.y, countWidth, row.height),
                new GUIContent(count, "Shape names this mesh shares with the inspected mesh."), SliderGui.DimMiniRightStyle);
        }
    }
}
