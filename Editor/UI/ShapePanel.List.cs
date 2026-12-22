using System.Text;
using UnityEditor;
using UnityEngine;

namespace BaviShapeSliders
{
    internal sealed partial class ShapePanel
    {
        const float LineHeight = SliderGui.RowHeight;
        const float ScrollbarWidth = 13f;
        ShapeTable _modelTable;
        string _modelSearch;
        bool _modelNonZero, _modelShared;
        int _modelFoldVersion = -1;
        int _gripRows;
        float _gripStartY;
        int _gripStartRows;

        void EnsureModel()
        {
            // Never rebuilt under a dragged slider: a row the filter would drop must keep its control until the release.
            if (GUIUtility.hotControl != 0 && _modelTable == _table) return;
            bool first = _modelTable == null;
            bool changed = _modelTable != _table || _modelSearch != _search || _modelNonZero != _nonZeroOnly ||
                           _modelShared != _sharedOnly || _modelFoldVersion != _foldVersion;
            bool filtering = !string.IsNullOrEmpty(_search) || _nonZeroOnly;
            // Rebuilt in the Layout pass only (Non-Zero follows the values, so once a frame while filtering).
            if (!first && (Event.current.type != EventType.Layout || !(changed || filtering))) return;
            _model.Build(_table, new ShapeSearch(_search), _nonZeroOnly, _folds, _sharedOnly);
            _modelTable = _table;
            _modelShared = _sharedOnly;
            _modelSearch = _search;
            _modelNonZero = _nonZeroOnly;
            _modelFoldVersion = _foldVersion;
        }

        void SetFolded(string key, bool folded)
        {
            bool changed = folded ? _folds.Add(key) : _folds.Remove(key);
            if (changed) _foldVersion++;
        }

        static readonly int GripHint = "BaviShapeSliders.ListGrip".GetHashCode();

        void DrawList()
        {
            // The grip's id is taken before any row: taken after them, it changed as soon as the list grew or shrank by a
            // row, Unity lost the drag, and the grip stopped after one row (the owner, 2026-11-29).
            int gripId = GUIUtility.GetControlID(GripHint, FocusType.Passive);
            EnsureModel();
            var lines = _model.Lines;
            if (lines.Count == 0)
            {
                Rect r = EditorGUI.IndentedRect(EditorGUILayout.GetControlRect());
                GUI.Label(r, _table.Rows.Count == 0 ? "No shapes." : "No shape matches.", SliderGui.DimMiniStyle);
                return;
            }

            // The list's height comes from its rows, so every pass of a frame draws the same rows. While its grip is
            // dragged it follows the mouse, past the last shape too; let go, it shows no more rows than it has.
            bool resizing = GUIUtility.hotControl == gripId;
            int rows = resizing ? _gripRows : Mathf.Min(SliderPrefs.ListRows, lines.Count);
            float viewHeight = rows * LineHeight;
            float total = lines.Count * LineHeight;
            bool bar = total > viewHeight;
            // In the Layout pass this rectangle is a stand-in; nothing below that decides which controls exist reads it.
            Rect area = EditorGUI.IndentedRect(GUILayoutUtility.GetRect(0f, viewHeight + 2f, GUILayout.ExpandWidth(true)));
            // The frame's width is the last repaint's: the next frame takes a new one, so every pass of a frame agrees.
            float width = _layoutWidth > 0f ? _layoutWidth : EditorGUIUtility.currentViewWidth - 60f;
            if (Event.current.type == EventType.Repaint && !Mathf.Approximately(_layoutWidth, area.width))
            {
                _layoutWidth = area.width;
                Repaint();
            }

            SliderGui.Fill(area, SliderGui.ListFill);
            SliderGui.Frame(area);
            Rect inner = new Rect(area.x + 1f, area.y + 1f, area.width - 2f, viewHeight);

            float before = _scroll;
            HandleWheel(inner, total - viewHeight);
            _scroll = Mathf.Clamp(_scroll, 0f, Mathf.Max(0f, total - viewHeight));
            if (bar)
                _scroll = GUI.VerticalScrollbar(new Rect(inner.xMax - ScrollbarWidth, inner.y, ScrollbarWidth, inner.height),
                    _scroll, viewHeight, 0f, total);
            if (!Mathf.Approximately(before, _scroll) && EditorGUIUtility.editingTextField)
            {
                // A value being typed belongs to a row that has moved: drop it rather than let it land on another row.
                GUIUtility.keyboardControl = 0;
                EditorGUIUtility.editingTextField = false;
            }

            float rowWidth = width - 2f - (bar ? ScrollbarWidth : 0f);
            Rect clip = new Rect(inner.x, inner.y, inner.width - (bar ? ScrollbarWidth : 0f), inner.height);
            int first = Mathf.Max(0, Mathf.FloorToInt(_scroll / LineHeight));
            int last = Mathf.Min(lines.Count - 1, Mathf.FloorToInt((_scroll + viewHeight - 0.01f) / LineHeight));
            bool showSlider = SliderWidth(rowWidth) > 0f;

            int indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;
            // In an inspector, foldouts draw their arrow in the margin left of their rectangle (hierarchy mode); inside
            // the list's clip that margin is cut off, and the category arrows did not show (the owner, 2026-11-29).
            bool hierarchy = EditorGUIUtility.hierarchyMode;
            EditorGUIUtility.hierarchyMode = false;
            bool shading = SliderPrefs.RowShading;
            bool colors = SliderPrefs.MeshColors && _table.Listed.Count > 1;
            GUI.BeginClip(clip);
            for (int i = first; i <= last; i++)
            {
                var line = lines[i];
                Rect r = new Rect(0f, i * LineHeight - _scroll, clip.width, LineHeight);
                if (shading && line.Kind == ShapeListModel.Kind.Row && (i & 1) == 1) SliderGui.Fill(r, SliderGui.AlternateRow);
                switch (line.Kind)
                {
                    case ShapeListModel.Kind.Section: DrawSectionLine(r, line); break;
                    case ShapeListModel.Kind.Heading: DrawHeadingLine(r, line, showSlider); break;
                    default: DrawShapeRow(r, line.Row, line.Depth, showSlider); break;
                }
                if (colors) MeshBar(r, line.Section);
            }
            // More rows below the last one shown: a fade and a small arrow (the owner: a hint that the list scrolls).
            if (bar && _scroll < total - viewHeight - 0.5f) SliderGui.MoreBelow(new Rect(0f, 0f, clip.width, clip.height));
            GUI.EndClip();
            EditorGUIUtility.hierarchyMode = hierarchy;
            EditorGUI.indentLevel = indent;

            DrawGrip(new Rect(area.x, area.yMax - 2f, area.width, 8f), gripId, rows);
            GUILayoutUtility.GetRect(0f, 6f);
        }

        /// <summary>A mesh's color, as a bar at the left of each of its lines (several meshes selected).</summary>
        void MeshBar(Rect r, string section)
        {
            if (section == null || Event.current.type != EventType.Repaint) return;
            if (!_sectionIndex.TryGetValue(section, out int index)) return;
            EditorGUI.DrawRect(new Rect(r.x, r.y, 3f, r.height), SliderGui.MeshColor(index));
        }

        void HandleWheel(Rect inner, float maxScroll)
        {
            Event e = Event.current;
            if (e.type != EventType.ScrollWheel || !inner.Contains(e.mousePosition)) return;
            if (GUIUtility.hotControl != 0) { e.Use(); return; }   // no scrolling under a dragged slider
            float delta = e.delta.y * LineHeight;
            // At either end the wheel goes on to scroll the inspector.
            if ((delta < 0f && _scroll <= 0f) || (delta > 0f && _scroll >= maxScroll)) return;
            _scroll += delta;
            e.Use();
            Repaint();
        }

        /// <summary>
        /// A grip under the list: drag it to show more or fewer rows (remembered on this machine). It starts from the rows
        /// shown (a short list shows fewer than the setting), so the list follows the mouse from the first pixel.
        /// </summary>
        void DrawGrip(Rect r, int id, int shownRows)
        {
            Event e = Event.current;
            EditorGUIUtility.AddCursorRect(r, MouseCursor.ResizeVertical);
            switch (e.GetTypeForControl(id))
            {
                case EventType.MouseDown:
                    if (e.button == 0 && r.Contains(e.mousePosition))
                    {
                        GUIUtility.hotControl = id;
                        _gripStartY = e.mousePosition.y;
                        _gripStartRows = shownRows;
                        _gripRows = shownRows;
                        e.Use();
                    }
                    break;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl == id)
                    {
                        int rows = Mathf.Clamp(_gripStartRows + Mathf.RoundToInt((e.mousePosition.y - _gripStartY) / LineHeight),
                            SliderPrefs.LeastRows, SliderPrefs.MostRows);
                        if (rows != _gripRows) { _gripRows = rows; SliderPrefs.ListRows = rows; Repaint(); }
                        e.Use();
                    }
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl == id) { GUIUtility.hotControl = 0; e.Use(); Repaint(); }
                    break;
                case EventType.Repaint:
                    float cx = r.center.x;
                    Color c = GUIUtility.hotControl == id || r.Contains(e.mousePosition) ? SliderGui.DimText : SliderGui.TickColor;
                    EditorGUI.DrawRect(new Rect(cx - 14f, r.y + 3f, 28f, 1f), c);
                    EditorGUI.DrawRect(new Rect(cx - 14f, r.y + 5f, 28f, 1f), c);
                    break;
            }
        }

        void DrawSectionLine(Rect r, ShapeListModel.Line line)
        {
            SliderGui.HeadingBand(r, SliderGui.SectionFill);
            bool open = !line.Folded;
            bool foldable = !_model.Filtering;
            bool now = open;
            if (foldable) now = EditorGUI.Foldout(new Rect(r.x + 4f, r.y, 14f, r.height), open, GUIContent.none, true);
            Rect title = new Rect(r.x + 18f, r.y, r.width - 100f, r.height);
            GUI.Label(title, SliderGui.Ellipsize(line.Title, SliderGui.SectionTitleStyle, title.width), SliderGui.SectionTitleStyle);
            if (line.Folded)
                GUI.Label(new Rect(r.xMax - 84f, r.y, 80f, r.height), line.Count + " shapes", SliderGui.DimMiniRightStyle);
            if (foldable && Event.current.type == EventType.MouseDown && Event.current.button == 0 && title.Contains(Event.current.mousePosition))
            {
                now = !open;
                Event.current.Use();
            }
            if (now != open) SetFolded(line.FoldKey, !now);
        }

        void DrawHeadingLine(Rect r, ShapeListModel.Line line, bool showSlider)
        {
            float indent = line.Depth * SliderGui.Indent;
            Rect strip = new Rect(r.x + indent, r.y, r.width - indent, r.height);
            SliderGui.HeadingBand(strip, SliderGui.HeadingFill);
            bool open = !line.Folded;
            bool foldable = line.Count > 0 && !_model.Filtering;
            bool now = open;
            if (foldable) now = EditorGUI.Foldout(new Rect(strip.x + 4f, strip.y, 14f, strip.height), open, GUIContent.none, true);

            bool slider = line.Row != null && line.Row.MarkerMoves;
            float right = slider ? ValueColumnsWidth(strip.width, showSlider) : 0f;
            Rect title = new Rect(strip.x + 18f, strip.y, strip.width - 18f - right - 70f - ClipStateIcon.Width, strip.height);
            string tip = line.Row != null
                ? "The shape \"" + line.Row.Name + "\" heads this category." + (slider ? " It moves vertices, so it keeps its slider." : string.Empty)
                : "VRChat's shapes: their names start with \"vrc.\".";
            GUI.Label(title, new GUIContent(SliderGui.Ellipsize(line.Title, SliderGui.HeadingTitleStyle, title.width), tip), SliderGui.HeadingTitleStyle);
            if (line.Folded || _model.Filtering)
                GUI.Label(new Rect(title.xMax + ClipStateIcon.Width, strip.y, 66f, strip.height), line.Count == 1 ? "1 shape" : line.Count + " shapes", SliderGui.DimMiniRightStyle);
            if (foldable && Event.current.type == EventType.MouseDown && Event.current.button == 0 && title.Contains(Event.current.mousePosition))
            {
                now = !open;
                Event.current.Use();
            }
            if (now != open) SetFolded(line.FoldKey, !now);
            DrawHeadingClipIcon(new Rect(title.xMax, strip.y, ClipStateIcon.Width, strip.height), line);
            if (slider) DrawValueColumns(new Rect(strip.xMax - right, strip.y, right, strip.height), line.Row, showSlider);
        }

        /// <summary>The clip icon of a category: a click leaves all its shapes out of the clips saved from the mesh, or takes them back.</summary>
        void DrawHeadingClipIcon(Rect r, ShapeListModel.Line line)
        {
            if (!_categoryRows.TryGetValue(line.FoldKey, out var rows) || rows.Count == 0) return;
            int left = 0;
            foreach (var row in rows) if (row.LeftOut) left++;
            var state = left == 0 ? ClipStateIcon.State.Saved : left == rows.Count ? ClipStateIcon.State.LeftOut : ClipStateIcon.State.Some;
            string shapes = rows.Count == 1 ? "this shape" : "these " + rows.Count + " shapes";
            string tip = left == 0 ? "Saved in clips. Click to leave " + shapes + " out of the clips you save from this mesh."
                : left == rows.Count ? "Left out of clips. Click to include " + shapes + " in clips again."
                : left + " of " + rows.Count + " shapes are left out of clips. Click to leave all of them out.";
            if (ClipStateIcon.Button(r, state, tip)) LeftOutShapes.Set(rows, left < rows.Count);
        }

        /// <summary>The name keeps this much room before the slider gets any.</summary>
        const float LeastNameWidth = 120f;

        static float FixedColumnsWidth => 4f + SliderGui.FieldWidth + 2f + SliderGui.MenuWidth + 2f;

        /// <summary>The slider's width for a row this wide, or 0 when only the number field fits (as Unity's slider).</summary>
        static float SliderWidth(float rowWidth)
        {
            float w = Mathf.Min(Mathf.Clamp(rowWidth * 0.42f, 70f, 320f), rowWidth - FixedColumnsWidth - LeastNameWidth - 28f);
            return w < 56f ? 0f : w;
        }

        static float ValueColumnsWidth(float rowWidth, bool showSlider) =>
            (showSlider ? Mathf.Max(56f, SliderWidth(rowWidth)) : 0f) + FixedColumnsWidth;

        void DrawShapeRow(Rect r, ShapeRow row, int depth, bool showSlider)
        {
            if (Event.current.type == EventType.Repaint)
                EditorGUI.DrawRect(new Rect(r.x, r.yMax - 1f, r.width, 1f), SliderGui.RowSeparator);
            float indent = 6f + depth * SliderGui.Indent;
            float right = ValueColumnsWidth(r.width, showSlider);
            bool badge = row.Members.Count > 1 || row.DrivenFollowers > 0;
            float badgeWidth = badge ? 28f : 0f;
            float iconWidth = row.LeftOut ? ClipStateIcon.Width : 0f;
            Rect name = new Rect(r.x + indent, r.y, Mathf.Max(0f, r.width - indent - right - badgeWidth - iconWidth - 4f), r.height);

            // Unity's property scope for the listed mesh's weight: bold for a prefab override, the Animation window's
            // tint, and Unity's own right-click menu (Copy, Paste, Revert, Add Key).
            SerializedProperty prop = LeadProperty(row);
            bool hover = r.Contains(Event.current.mousePosition);
            var label = new GUIContent(row.Name, hover ? RowTooltip(row) : null);
            if (prop != null) label = EditorGUI.BeginProperty(r, label, prop);

            GUIStyle nameStyle = SliderGui.RowNameStyle;
            GUI.Label(name, new GUIContent(SliderGui.Ellipsize(row.Name, nameStyle, name.width), label.tooltip), nameStyle);
            if (badge)
            {
                bool mixed = row.IsMixed;
                GUI.Label(new Rect(name.xMax + iconWidth, r.y, badgeWidth, r.height), new GUIContent("+" + (row.Members.Count - 1), label.tooltip),
                    mixed ? SliderGui.WarningMiniStyle : SliderGui.DimMiniStyle);
            }
            if (!row.LeftOut) ClipStateIcon.Reserve();
            else if (ClipStateIcon.Button(new Rect(name.xMax, r.y, iconWidth, r.height), ClipStateIcon.State.LeftOut,
                    "Left out of clips. Click to include this shape in clips again."))
                LeftOutShapes.Set(new[] { row }, false);
            DrawValueColumns(new Rect(r.xMax - right, r.y, right, r.height), row, showSlider);
            if (prop != null) EditorGUI.EndProperty();
        }

        SerializedProperty LeadProperty(ShapeRow row)
        {
            if (row.Members.Count == 0) return null;
            var lead = row.Lead;
            if (!lead.IsValid || !_objects.TryGetValue(lead.Renderer, out var so)) return null;
            SerializedProperty weights = so.FindProperty(ShapeWriter.WeightsProperty);
            if (weights == null || lead.Index >= weights.arraySize) return null;
            return weights.GetArrayElementAtIndex(lead.Index);
        }

        /// <summary>The slider, the number field and the ⋮ of a shape, right-aligned in <paramref name="r"/>.</summary>
        void DrawValueColumns(Rect r, ShapeRow row, bool showSlider)
        {
            Rect menu = new Rect(r.xMax - SliderGui.MenuWidth - 2f, r.y, SliderGui.MenuWidth, r.height);
            Rect field = new Rect(menu.x - 2f - SliderGui.FieldWidth, r.y, SliderGui.FieldWidth, r.height);
            Rect slider = new Rect(r.x, r.y, Mathf.Max(0f, field.x - 4f - r.x), r.height);
            SliderRange.ForShape(SliderPrefs.Range, row.FrameMin, row.FrameMax, out float min, out float max);

            float value = row.Value;
            using (new EditorGUI.DisabledScope(row.LeadDriven))
            {
                if (showSlider)
                {
                    EditorGUI.BeginChangeCheck();
                    float raw = SliderGui.TickSlider(SliderGui.Middle(slider, SliderGui.LineHeight), value, min, max, SliderPrefs.Snap);
                    if (EditorGUI.EndChangeCheck())
                    {
                        SnapMode mode = ShapeSnap.Effective(SliderPrefs.Snap, EditorGUI.actionKey);
                        float snapped = ShapeSnap.Apply(raw, min, max, mode);
                        if (!snapped.Equals(value) || row.IsMixed) ApplyRow(row, snapped, drag: true);
                    }
                }

                // A value outside 0 to 100 is quietly tinted: VRChat clamps it (the owner: a subtle warning, not a box).
                bool outside = SliderRange.OutsideLegacyRange(value);
                Color fieldBg = GUI.backgroundColor;
                if (outside) GUI.backgroundColor = SliderGui.OutsideRangeTint;
                EditorGUI.showMixedValue = row.IsMixed;
                EditorGUI.BeginChangeCheck();
                float typed = EditorGUI.DelayedFloatField(SliderGui.Middle(field, SliderGui.LineHeight), value);
                if (EditorGUI.EndChangeCheck()) ApplyRow(row, typed, drag: false);
                EditorGUI.showMixedValue = false;
                GUI.backgroundColor = fieldBg;
                if (outside) GUI.Label(field, OutsideTip);
            }

            if (SliderGui.MenuButton(menu, "More actions for this shape")) ShowRowMenu(row);
        }

        static readonly GUIContent OutsideTip = new GUIContent(string.Empty,
            "Outside 0 to 100: VRChat clamps shape values to 0 to 100, so the uploaded avatar uses 0 or 100 here.");

        string RowTooltip(ShapeRow row)
        {
            var sb = new StringBuilder(row.Name);
            if (row.LeadDriven)
                sb.Append("\nModular Avatar's Blendshape Sync sets this shape from its reference mesh, so it is not changed here.");
            if (row.Members.Count > 1)
            {
                bool mixed = row.IsMixed;
                sb.Append(mixed ? "\nThe meshes differ now; a change sets them all to one value:" : "\nAlso sets it on:");
                int shown = 0;
                int from = mixed ? 0 : 1;
                for (int i = from; i < row.Members.Count && shown < 8; i++, shown++)
                {
                    var m = row.Members[i];
                    sb.Append("\n  ").Append(AvatarScope.PathUnder(_root, m.Renderer.transform));
                    if (mixed) sb.Append(": ").Append(m.Weight.ToString("0.###"));
                }
                int more = row.Members.Count - from - shown;
                if (more > 0) sb.Append("\n  and ").Append(more).Append(" more");
            }
            if (SliderRange.OutsideLegacyRange(row.Value)) sb.Append('\n').Append(OutsideTip.tooltip);
            if (row.DrivenFollowers > 0)
                sb.Append("\n").Append(row.DrivenFollowers).Append(row.DrivenFollowers == 1 ? " mesh" : " meshes")
                    .Append(" left to Modular Avatar's Blendshape Sync.");
            return sb.ToString();
        }

        void ApplyRow(ShapeRow row, float value, bool drag)
        {
            int group = -1;
            if (drag) { if (_dragGroup < 0) _dragGroup = ShapeChanges.BeginUndo("Set Shape Value"); }
            else group = ShapeChanges.BeginUndo("Set Shape Value");
            var report = ShapeChanges.SetRow(row, value);
            if (group >= 0) ShapeChanges.EndUndo(group);
            if (report.Animated > 0)
                SetStatus(ClipPreview.Active
                    ? "The Clips window shows a clip on the avatar: turn off its preview, or press Done, to change this shape here."
                    : "The clip being previewed animates this shape: turn on recording in the Animation window to change it.", true);
        }
    }
}
