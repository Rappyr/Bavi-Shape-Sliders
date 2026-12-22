using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BaviShapeSliders
{
    /// <summary>
    /// The Clips window (design B, the owner's choice of 2026-12-21; Docs/clips.md and its interactive draft). Opened by
    /// the panel's Clips… button, or by a clip dropped on the panel. It works on the mesh in the inspector:
    ///
    /// - Left: the clips that key this mesh (<see cref="ClipIndex"/>), a search that also lists other clips of the
    ///   project, and Save as Clip ▾ (the mesh's non-zero or all values, or the clipboard's, as a new clip).
    /// - Right: one clip at one key frame. Viewing: every shape it keys, ticked; the search, Non-Zero and the ticks choose;
    ///   Paste N onto Body sets them on the mesh (the selected mesh only, one Undo step). Edit Clip: the side turns red,
    ///   the sliders key the clip at once (Undo), Mesh Shapes also lists the mesh's other shapes to add, All Frames sets
    ///   every key frame. Done ends it.
    ///
    /// The panel's sliders always set the mesh. The avatar shows the clip only through <see cref="ClipPreview"/>, which
    /// never writes the mesh; the preview ends before a paste writes, so the result shows and stays.
    /// </summary>
    internal sealed class ClipsWindow : EditorWindow
    {
        const float LeftWidth = 210f, Row = 20f, Bar = 22f, Pad = 4f;
        const string P = "BaviShapeSliders.Clips.";

        // Kept over a script reload (the window comes back on the same mesh and clip, still editing).
        [SerializeField] SkinnedMeshRenderer _mesh;
        [SerializeField] AnimationClip _clip;
        [SerializeField] bool _editing, _allFrames;
        Transform _avatar;
        string _clipSearch = string.Empty, _shapeSearch = string.Empty;
        bool _nonZero;
        List<ShapeRow> _shown = new List<ShapeRow>();
        int _frame;
        int _dragGroup = -1;
        Vector2 _leftScroll, _rightScroll;
        string _status;
        bool _statusWarns;
        readonly HashSet<string> _unticked = new HashSet<string>();

        // Built again when something changes (the clip, the frame, an edit, Undo, the project), never under a drag.
        bool _dirty = true;
        ShapeTable _table;
        List<SkinnedMeshRenderer> _synced = new List<SkinnedMeshRenderer>();
        List<ClipIndex.Entry> _entries = new List<ClipIndex.Entry>();
        bool _entriesDirty = true;
        List<AnimationClip> _others = new List<AnimationClip>();
        string _othersFor;
        List<float> _keyTimes = new List<float> { 0f };
        Transform _pathRoot;
        string _meshPath = string.Empty;
        readonly Dictionary<string, float> _values = new Dictionary<string, float>();
        readonly List<ShapeRow> _rows = new List<ShapeRow>();
        bool _readOnly;

        UnityEditor.IMGUI.Controls.SearchField _clipSearchField, _shapeSearchField;

        static bool MeshShapes
        {
            get => EditorPrefs.GetBool(P + "MeshShapes", true);
            set => EditorPrefs.SetBool(P + "MeshShapes", value);
        }

        static bool PreviewOn
        {
            get => EditorPrefs.GetBool(P + "Preview", true);
            set => EditorPrefs.SetBool(P + "Preview", value);
        }

        // ── Opening ──

        /// <summary>Opens the window for a mesh, with <paramref name="clip"/> shown when given.</summary>
        public static void Open(SkinnedMeshRenderer mesh, AnimationClip clip = null)
        {
            var w = GetWindow<ClipsWindow>();
            w.titleContent = new GUIContent("Clips", ClipIcon);
            w.minSize = new Vector2(560f, 320f);
            w.SetMesh(mesh);
            if (clip != null) w.Choose(clip);
            w.Show();
            w.Focus();
        }

        void OnEnable()
        {
            titleContent = new GUIContent("Clips", ClipIcon);
            Undo.undoRedoEvent += OnUndo;
            EditorApplication.hierarchyChanged += OnHierarchy;
            ClipIndex.VersionChanged += MarkDirty;
            LeftOutShapes.Changed += LeftOutChanged;
            if (_mesh != null) _avatar = AvatarScope.FindRoot(_mesh.transform);
            _dirty = true;
        }

        void OnDisable()
        {
            Undo.undoRedoEvent -= OnUndo;
            EditorApplication.hierarchyChanged -= OnHierarchy;
            ClipIndex.VersionChanged -= MarkDirty;
            LeftOutShapes.Changed -= LeftOutChanged;
            EndDrag();
            ClipPreview.Stop();
        }

        // The panel's clip icons: Save as Clip here leaves the same shapes out.
        void LeftOutChanged()
        {
            if (_table != null) LeftOutShapes.Assign(_table);
        }

        void OnHierarchy()
        {
            // The mesh deleted: its clip must not stay shown on the synced meshes.
            if (_mesh == null) EndForDeletedMesh();
            MarkDirty();
        }

        void EndForDeletedMesh()
        {
            _editing = false;
            if (ClipPreview.Active) ClipPreview.Stop();
        }

        void OnSelectionChange()
        {
            // The window follows the mesh selected; a clip or another object selected leaves it as it is.
            GameObject go = Selection.activeGameObject;
            var r = go != null ? go.GetComponent<SkinnedMeshRenderer>() : null;
            if (r != null && r != _mesh && !EditorUtility.IsPersistent(r) && r.sharedMesh != null && r.sharedMesh.blendShapeCount > 0)
            {
                SetMesh(r);
                Repaint();
            }
        }

        void SetMesh(SkinnedMeshRenderer mesh)
        {
            if (mesh == _mesh) return;
            ClipPreview.Stop();
            _editing = false;
            _mesh = mesh;
            _avatar = mesh != null ? AvatarScope.FindRoot(mesh.transform) : null;
            _clip = null;
            _unticked.Clear();
            _picked.Clear();
            _status = null;
            _entriesDirty = true;
            MarkDirty();
        }

        // The avatar's clips are read again only: for another mesh, when a clip or controller file changed
        // (ClipIndex.Version, from ClipAssetWatcher), and when the user comes back to the window (an outfit or a VRCFury
        // toggle may have been added in the meantime). Never per hierarchy or project change, never under a drag.
        long _entriesVersion = -1;

        void OnFocus()
        {
            _entriesDirty = true;
            MarkDirty();
            // Back from the Animation window, which the preview gave way to.
            if (ClipPreview.GaveWay && ClipPreview.CanStart) UpdatePreview();
        }

        // Clips opened here this session that the avatar does not use yet (dropped, found by the search, saved as new):
        // they stay in the list for this mesh, so a new clip does not vanish once another is picked.
        readonly List<AnimationClip> _picked = new List<AnimationClip>();

        void Choose(AnimationClip clip)
        {
            if (clip == _clip) return;
            EndDrag();
            if (clip != null && !_picked.Contains(clip)) { _picked.Add(clip); _entriesDirty = true; }
            _clip = clip;
            _editing = false;
            _unticked.Clear();
            _status = null;
            _frame = 0;
            _dirty = true;
            Rebuild();
            _allFrames = !ClipShapes.AnyChanges(clip);
            UpdatePreview();
        }

        void OnUndo(in UndoRedoInfo info)
        {
            if (ClipPreview.Replaying) return;
            _dirty = true;
            ClipPreview.AfterUndo(info.undoName, info.isRedo);
            Repaint();
        }

        void MarkDirty()
        {
            _dirty = true;
            Repaint();
        }

        // ── Building ──

        void Rebuild()
        {
            if (!_dirty || GUIUtility.hotControl != 0) return;
            _dirty = false;
            _rows.Clear();
            _values.Clear();
            _synced = new List<SkinnedMeshRenderer>();
            if (_mesh == null || _mesh.sharedMesh == null) { _table = null; return; }

            if (SliderPrefs.Sync)
                foreach (var r in AvatarScope.Renderers(_avatar))
                    if (r != _mesh && !SliderPrefs.IsExcluded(r)) _synced.Add(r);
            _table = ShapeTable.Build(new[] { _mesh }, _synced, SliderPrefs.Sync, null, SliderPrefs.LeaveMaSyncedShapes);
            _table.AssignCategories(SliderPrefs.SeparatorCategories, SliderPrefs.VrcCategory);
            LeftOutShapes.Assign(_table);
            // The avatar's clips: read again only as _entriesVersion says (above OnFocus).
            if (_entriesDirty || _entriesVersion != ClipIndex.Version)
            {
                _entriesDirty = false;
                _entriesVersion = ClipIndex.Version;
                _entries = ClipIndex.ClipsFor(_mesh, _avatar);
                var added = new List<AnimationClip>(_picked);
                added.AddRange(ClipSave.Saved(_mesh));   // saved here or from the panel, not used by the avatar yet
                foreach (var clip in added)
                {
                    if (clip == null || _entries.Exists(e => e.Clip == clip)) continue;
                    _entries.Add(new ClipIndex.Entry
                    {
                        Clip = clip, Name = clip.name, AssetPath = AssetDatabase.GetAssetPath(clip),
                    });
                }
                _entries.Sort((a, b) => string.Compare(a.Name, b.Name, System.StringComparison.OrdinalIgnoreCase));
            }

            if (_clip == null) { _editing = false; return; }
            _keyTimes = ClipShapes.KeyTimes(_clip);
            _frame = Mathf.Clamp(_frame, 0, _keyTimes.Count - 1);
            _pathRoot = ClipShapes.RootFor(_clip, _avatar, _mesh);
            _meshPath = ClipShapes.PathOf(_pathRoot, _mesh.transform);
            foreach (var pair in ClipShapes.ValuesAt(_clip, _meshPath, Time)) _values[pair.Key] = pair.Value;
            _readOnly = ClipShapes.IsReadOnly(_clip);
            if (_readOnly && _editing) _editing = false;
        }

        float Time => _keyTimes.Count > 0 ? _keyTimes[Mathf.Clamp(_frame, 0, _keyTimes.Count - 1)] : 0f;

        bool Keyed(string shape) => _values.ContainsKey(shape);

        /// <summary>The rows shown on the right: the clip's shapes (and, editing with Mesh Shapes, the mesh's others), filtered.</summary>
        List<ShapeRow> Shown()
        {
            var list = new List<ShapeRow>();
            if (_table == null || _clip == null) return list;
            var search = new ShapeSearch(_shapeSearch);
            foreach (var row in _table.Rows)
            {
                bool keyed = Keyed(row.Name);
                if (!keyed && !(_editing && MeshShapes)) continue;
                if (row.IsMarker && !keyed) continue;
                if (!search.MatchesNormalized(row.SearchKey)) continue;
                if (_nonZero && (!keyed || Mathf.Abs(_values[row.Name]) < ShapeRow.MixedTolerance)) continue;
                list.Add(row);
            }
            return list;
        }

        // ── Preview ──

        void UpdatePreview()
        {
            bool want = _clip != null && _mesh != null && (PreviewOn || _editing);
            if (!want) { ClipPreview.Stop(); return; }
            Transform root = ClipShapes.RootFor(_clip, _avatar, _mesh);
            if (root == null) { ClipPreview.Stop(); return; }
            if (!ClipPreview.Show(root.gameObject, _clip, Time))
                SetStatus(ClipPreview.WhyNot ?? "A clip is not shown on a prefab file: place the avatar in the scene to see it.", true);
        }

        // ── Drawing ──

        void OnGUI()
        {
            if (_dragGroup >= 0 && GUIUtility.hotControl == 0) EndDrag();
            if (Event.current.type == EventType.Layout)
            {
                if (_mesh == null) EndForDeletedMesh();
                Rebuild();
                // The shown rows change only in the Layout pass and never under a drag: a row that leaves the list
                // mid-drag (Non-Zero, a value dragged to 0) would hand its slider's control to the next row.
                if (GUIUtility.hotControl == 0) _shown = Shown();
                // Something outside ended the preview while editing (a save, Play Mode, a reload): show the clip again.
                if (_editing && _clip != null && !ClipPreview.Active && !ClipPreview.GaveWay && ClipPreview.CanStart &&
                    !EditorUtility.IsPersistent(_mesh)) UpdatePreview();
            }
            HandleDrop(new Rect(0f, 0f, position.width, position.height));

            if (_mesh == null)
            {
                GUI.Label(new Rect(10f, 10f, position.width - 20f, 40f),
                    "Select a mesh with shapes, then open Clips… from its BlendShapes.", SliderGui.DimMiniStyle);
                return;
            }

            Rect left = new Rect(0f, 0f, LeftWidth, position.height);
            Rect right = new Rect(LeftWidth + 1f, 0f, position.width - LeftWidth - 1f, position.height);
            SliderGui.Fill(new Rect(LeftWidth, 0f, 1f, position.height), SliderGui.FrameBorder);
            DrawLeft(left);
            DrawRight(right);
        }

        void DrawLeft(Rect r)
        {
            float y = r.y + Pad;
            _clipSearchField ??= new UnityEditor.IMGUI.Controls.SearchField();
            string s = _clipSearchField.OnGUI(new Rect(r.x + Pad, y, r.width - Pad * 2f, 18f), _clipSearch);
            if (s != _clipSearch) { _clipSearch = s; _leftScroll = Vector2.zero; }
            y += 22f;

            if (_othersFor != _clipSearch && Event.current.type == EventType.Layout)
            {
                _othersFor = _clipSearch;
                _others = ClipIndex.Search(_clipSearch);
            }
            var search = new ShapeSearch(_clipSearch);
            var listed = new List<ClipIndex.Entry>();
            foreach (var e in _entries) if (search.Matches(e.Name)) listed.Add(e);
            var others = new List<AnimationClip>();
            var listedPaths = new HashSet<string>();
            foreach (var e in _entries) listedPaths.Add(e.AssetPath);
            foreach (var c in _others) if (c != null && !listedPaths.Contains(AssetDatabase.GetAssetPath(c))) others.Add(c);

            float footH = 26f;
            Rect list = new Rect(r.x, y, r.width, r.yMax - y - footH);
            int lines = 1 + Mathf.Max(1, listed.Count) + (search.IsEmpty ? 0 : 1 + Mathf.Max(1, others.Count));
            Rect content = new Rect(0f, 0f, list.width - 14f, lines * Row);
            SliderGui.Fill(list, SliderGui.ListFill);
            _leftScroll = GUI.BeginScrollView(list, _leftScroll, content, false, false);
            float ly = 0f;
            Heading(new Rect(0f, ly, content.width, Row), "Clips for " + _mesh.name); ly += Row;
            if (listed.Count == 0)
            {
                GUI.Label(new Rect(8f, ly, content.width - 12f, Row), search.IsEmpty ? "No clip of this avatar keys this mesh. Search, or drop a clip here." : "No match.", SliderGui.DimMiniStyle);
                ly += Row;
            }
            foreach (var e in listed)
            {
                ClipRow(new Rect(0f, ly, content.width, Row), e.Name, ClipIndex.KeyFrames(e.Clip), () => e.Clip,
                    _clip != null && _clip == e.Clip);
                ly += Row;
            }
            if (!search.IsEmpty)
            {
                Heading(new Rect(0f, ly, content.width, Row), "Other Clips"); ly += Row;
                if (others.Count == 0) { GUI.Label(new Rect(8f, ly, content.width - 12f, Row), "No match.", SliderGui.DimMiniStyle); ly += Row; }
                foreach (var c in others)
                {
                    AnimationClip clip = c;
                    ClipRow(new Rect(0f, ly, content.width, Row), clip.name, 0, () => clip, clip == _clip);
                    ly += Row;
                }
            }
            GUI.EndScrollView();

            Rect save = new Rect(r.x + Pad, r.yMax - footH + 3f, r.width - Pad * 2f, 20f);
            if (EditorGUI.DropdownButton(save, new GUIContent("Save as Clip", "Save " + _mesh.name + "'s shape values as a new clip: one key at frame 0, " +
                    "on " + _mesh.name + " and each synced mesh with the shape."), FocusType.Passive))
                SaveMenu(save);
        }

        void SaveMenu(Rect from)
        {
            var menu = new GenericMenu();
            ClipPreview.WithOwnValues(() => AddValueItems(menu));   // once for both: the clip shown ends and starts again only once
            var read = ShapeValueText.Read(EditorGUIUtility.systemCopyBuffer);
            if (read.Entries.Count > 0 && read.FormatNumber <= ShapeValueText.Format)
            {
                var missing = new List<string>();
                var keys = ClipTransfer.KeysOf(_table, _avatar, read.Entries, missing);
                int leftOut = ClipSave.LeftOutCount(ClipTransfer.KeysOf(_table, _avatar, read.Entries, new List<string>(), withLeftOut: true), keys);
                ClipSave.AddItem(menu, "Clipboard Values…", keys, leftOut > 0 ? ClipSave.AllLeftOut : "none of its shapes is on this mesh",
                    () => SaveAsClip(keys, "the clipboard's values", missing, leftOut));
            }
            else menu.AddDisabledItem(new GUIContent("Clipboard Values… (copy shape values first)"));
            menu.DropDown(from);
        }

        void AddValueItems(GenericMenu menu)
        {
            foreach (bool nonZero in new[] { true, false })
            {
                var keys = ClipTransfer.KeysOf(_table.Rows, _avatar, nonZero);
                int leftOut = ClipSave.LeftOutCount(ClipTransfer.KeysOf(_table.Rows, _avatar, nonZero, withLeftOut: true), keys);
                ClipSave.AddItem(menu, nonZero ? "Non-Zero Values…" : "All Values…", keys, leftOut > 0 ? ClipSave.AllLeftOut : "every shape is at 0",
                    () => SaveAsClip(keys, (nonZero ? "the non-zero values of " : "every value of ") + _mesh.name, null, leftOut));
            }
        }

        void Heading(Rect r, string title)
        {
            SliderGui.HeadingBand(r, SliderGui.SectionFill);
            GUI.Label(new Rect(r.x + 6f, r.y, r.width - 8f, r.height), title, SliderGui.CaptionStyle);
        }

        void ClipRow(Rect r, string name, int keyFrames, System.Func<AnimationClip> load, bool selected)
        {
            if (selected) SliderGui.Fill(r, new Color(0.17f, 0.36f, 0.53f, EditorGUIUtility.isProSkin ? 1f : 0.45f));
            else if (r.Contains(Event.current.mousePosition)) SliderGui.Fill(r, SliderGui.RowRule);
            GUI.DrawTexture(new Rect(r.x + 8f, r.y + 2f, 16f, 16f), ClipIcon, ScaleMode.ScaleToFit);
            float countW = keyFrames > 1 ? 52f : 0f;
            GUI.Label(new Rect(r.x + 28f, r.y, r.width - 30f - countW, r.height), name, SliderGui.RowNameStyle);
            if (keyFrames > 1) GUI.Label(new Rect(r.xMax - countW - 4f, r.y, countW, r.height), keyFrames + " frames", SliderGui.DimMiniRightStyle);
            if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && r.Contains(Event.current.mousePosition))
            {
                AnimationClip clip = load();
                if (clip != null) Choose(clip);
                Event.current.Use();
            }
        }

        void DrawRight(Rect r)
        {
            if (_clip == null)
            {
                GUI.Label(new Rect(r.x + 10f, r.y + 10f, r.width - 20f, 40f), "Pick a clip at the left, or drop one here.", SliderGui.DimMiniStyle);
                return;
            }
            float y = r.y;
            Rect caption = new Rect(r.x, y, r.width, Bar);
            DrawCaption(caption);
            y += Bar;

            if (_keyTimes.Count > 1)
            {
                DrawFrameRow(new Rect(r.x + Pad, y + 2f, r.width - Pad * 2f, Row));
                y += Row + 4f;
            }
            DrawShapeTools(new Rect(r.x + Pad, y + 2f, r.width - Pad * 2f, Row));
            y += Row + 4f;

            float foot = 26f + (_status != null ? 18f : 0f);
            Rect list = new Rect(r.x + Pad, y, r.width - Pad * 2f, r.yMax - y - foot);
            List<ShapeRow> shown = _shown;
            DrawShapes(list, shown);
            if (_editing) DrawEditFrame(new Rect(r.x, r.y, r.width, r.height));

            float fy = r.yMax - foot;
            if (_status != null)
            {
                GUI.Label(new Rect(r.x + Pad + 2f, fy, r.width - Pad * 2f, 18f), new GUIContent(_status, _status),
                    _statusWarns ? SliderGui.WarningMiniStyle : SliderGui.DimMiniStyle);
                fy += 18f;
            }
            DrawFoot(new Rect(r.x + Pad, fy + 3f, r.width - Pad * 2f, 20f), shown);
        }

        void DrawCaption(Rect r)
        {
            if (_editing)
            {
                SliderGui.Fill(r, EditFill);
                Rect done = new Rect(r.xMax - 70f, r.y + 2f, 64f, 18f);
                GUI.Label(new Rect(r.x + 8f, r.y, done.x - r.x - 12f, r.height), new GUIContent("Editing " + _clip.name, RecordIcon), SliderGui.CardTitleStyle);
                if (GUI.Button(done, new GUIContent("Done", "End editing: the clip keeps every change (each was written as you made it)."))) EndEditing();
                return;
            }
            SliderGui.HeaderBar(r);
            Rect edit = new Rect(r.xMax - 94f, r.y + 2f, 88f, 18f);
            Rect eye = new Rect(edit.x - 28f, r.y + 2f, 24f, 18f);
            Rect name = new Rect(r.x + 6f, r.y, eye.x - r.x - 10f, r.height);
            if (GUI.Button(name, new GUIContent(_clip.name, ClipIcon, "Show the clip in the Project window."), SliderGui.CardTitleStyle))
                EditorGUIUtility.PingObject(_clip);
            // The eye shows what the avatar shows now (a paste onto the mesh ends the preview, so its result shows).
            bool on = ClipPreview.Active && ClipPreview.Clip == _clip;
            bool now = GUI.Toggle(eye, on, new GUIContent(on ? EyeOn : EyeOff,
                on ? "The avatar shows the clip. Nothing is set on the mesh." : "Show the clip on the avatar. Nothing is set on the mesh."), EditorStyles.miniButton);
            if (now != on) { PreviewOn = now; UpdatePreview(); }
            using (new EditorGUI.DisabledScope(_readOnly))
            {
                var c = new GUIContent(" Edit Clip", RecordIcon, _readOnly
                    ? "This clip cannot be changed (it is inside a model file, or read-only)."
                    : "The sliders here key the clip; the mesh is not changed.");
                if (GUI.Button(edit, c)) StartEditing();
            }
        }

        void DrawEditFrame(Rect r)
        {
            if (Event.current.type != EventType.Repaint) return;
            Color c = EditBorder;
            EditorGUI.DrawRect(new Rect(r.x, r.y, r.width, 2f), c);
            EditorGUI.DrawRect(new Rect(r.x, r.yMax - 2f, r.width, 2f), c);
            EditorGUI.DrawRect(new Rect(r.x, r.y, 2f, r.height), c);
            EditorGUI.DrawRect(new Rect(r.xMax - 2f, r.y, 2f, r.height), c);
        }

        void DrawFrameRow(Rect r)
        {
            GUI.Label(new Rect(r.x, r.y, 48f, r.height), "Frame", EditorStyles.label);
            float x = r.x + 50f;
            int n = _keyTimes.Count;
            if (GUI.Button(new Rect(x, r.y + 1f, 26f, 18f), new GUIContent(PrevIcon, "The key frame before (wraps around)."), EditorStyles.miniButtonLeft))
                StepFrame(-1);
            int frameNumber = Mathf.RoundToInt(Time * (_clip.frameRate > 0f ? _clip.frameRate : 60f));
            GUI.Label(new Rect(x + 26f, r.y, 64f, r.height), new GUIContent((_frame + 1) + " of " + n, "Frame " + frameNumber + " of the clip."),
                new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter });
            if (GUI.Button(new Rect(x + 90f, r.y + 1f, 26f, 18f), new GUIContent(NextIcon, "The next key frame (wraps around)."), EditorStyles.miniButtonRight))
                StepFrame(1);
            if (_editing)
            {
                float allW = SliderGui.Width(EditorStyles.miniButton, "All Frames") + 14f;
                Rect all = new Rect(r.xMax - allW, r.y, allW, r.height);
                bool now = SliderGui.ToggleButton(all, _allFrames, new GUIContent("All Frames",
                    "On: a change sets the shape at every key frame, to one value. Off: at the key frame shown only."), EditorStyles.miniButton);
                if (now != _allFrames) _allFrames = now;
            }
        }

        void StepFrame(int by)
        {
            int n = _keyTimes.Count;
            _frame = ((_frame + by) % n + n) % n;
            _dirty = true;
            Rebuild();
            if (ClipPreview.Active) ClipPreview.Show(ClipShapes.RootFor(_clip, _avatar, _mesh).gameObject, _clip, Time);
        }

        void DrawShapeTools(Rect r)
        {
            float x = r.x;
            if (!_editing)
            {
                var shown = _shown;
                int ticked = 0;
                foreach (var row in shown) if (!_unticked.Contains(row.Name)) ticked++;
                bool all = shown.Count > 0 && ticked == shown.Count;
                EditorGUI.showMixedValue = ticked > 0 && ticked < shown.Count;
                bool now = EditorGUI.Toggle(new Rect(x, r.y + 1f, 16f, 18f), all);
                EditorGUI.showMixedValue = false;
                if (now != all) foreach (var row in shown) { if (now) _unticked.Remove(row.Name); else _unticked.Add(row.Name); }
                x += 20f;
            }
            float right = r.xMax;
            if (_editing)
            {
                float msW = SliderGui.Width(EditorStyles.miniButton, "Mesh Shapes") + 14f;
                Rect ms = new Rect(right - msW, r.y, msW, r.height);
                bool on = MeshShapes;
                bool now = SliderGui.ToggleButton(ms, on, new GUIContent("Mesh Shapes",
                    "Also list this mesh's shapes the clip does not key (gray). Move one to add it to the clip."), EditorStyles.miniButtonRight);
                if (now != on) MeshShapes = now;
                right = ms.x;
            }
            float nzW = SliderGui.Width(EditorStyles.miniButton, "Non-Zero") + 14f;
            Rect nz = new Rect(right - nzW, r.y, nzW, r.height);
            bool nzNow = SliderGui.ToggleButton(nz, _nonZero, new GUIContent("Non-Zero", "Show only shapes whose value here is not 0."),
                _editing ? EditorStyles.miniButtonLeft : EditorStyles.miniButton);
            if (nzNow != _nonZero) _nonZero = nzNow;
            _shapeSearchField ??= new UnityEditor.IMGUI.Controls.SearchField();
            string s = _shapeSearchField.OnGUI(new Rect(x, r.y + 1f, nz.x - x - 4f, 18f), _shapeSearch);
            if (s != _shapeSearch) { _shapeSearch = s; _rightScroll = Vector2.zero; }
        }

        void DrawShapes(Rect r, List<ShapeRow> shown)
        {
            SliderGui.Fill(r, SliderGui.ListFill);
            // Category headings where the category changes, so a long face reads as the creator ordered it.
            var lines = new List<(ShapeRow row, string heading)>();
            string last = null;
            foreach (var row in shown)
            {
                string cat = row.IsMarker ? null : row.Category;
                if (cat != null && cat != last) lines.Add((null, cat));
                last = cat;
                lines.Add((row, null));
            }
            if (shown.Count == 0)
            {
                string why = _values.Count == 0 && !(_editing && MeshShapes) ? "The clip keys no shape of this mesh."
                    : _editing && !MeshShapes ? "No match. Mesh Shapes also lists the mesh's other shapes." : "No match.";
                GUI.Label(new Rect(r.x + 8f, r.y + 4f, r.width - 16f, Row), why, SliderGui.DimMiniStyle);
                return;
            }
            Rect content = new Rect(0f, 0f, r.width - 14f, lines.Count * Row);
            _rightScroll = GUI.BeginScrollView(r, _rightScroll, content, false, true);
            int first = Mathf.Max(0, Mathf.FloorToInt(_rightScroll.y / Row) - 1);
            int lastLine = Mathf.Min(lines.Count, first + Mathf.CeilToInt(r.height / Row) + 2);
            for (int i = first; i < lastLine; i++)
            {
                Rect line = new Rect(0f, i * Row, content.width, Row);
                if (lines[i].row == null)
                {
                    SliderGui.HeadingBand(line, SliderGui.HeadingFill);
                    GUI.Label(new Rect(line.x + 6f, line.y, line.width - 8f, line.height), lines[i].heading, SliderGui.HeadingTitleStyle);
                }
                else DrawShapeRow(line, lines[i].row);
            }
            GUI.EndScrollView();
        }

        void DrawShapeRow(Rect r, ShapeRow row)
        {
            bool keyed = Keyed(row.Name);
            float value = keyed ? _values[row.Name] : 0f;
            float x = r.x + 8f;
            if (!_editing)
            {
                bool ticked = !_unticked.Contains(row.Name);
                bool now = EditorGUI.Toggle(new Rect(x, r.y + 2f, 16f, 16f), ticked);
                if (now != ticked) { if (now) _unticked.Remove(row.Name); else _unticked.Add(row.Name); }
                x += 20f;
            }
            Rect menu = new Rect(r.xMax - SliderGui.MenuWidth - 2f, r.y, SliderGui.MenuWidth, r.height);
            Rect field = new Rect(menu.x - 2f - SliderGui.FieldWidth, r.y, SliderGui.FieldWidth, r.height);
            float nameW = Mathf.Min(170f, (field.x - x) * 0.45f);
            Rect name = new Rect(x, r.y, nameW, r.height);
            Rect slider = new Rect(name.xMax + 4f, r.y, Mathf.Max(0f, field.x - 6f - name.xMax), r.height);
            GUI.Label(name, new GUIContent(row.Name, row.Name), keyed ? SliderGui.RowNameStyle : UnkeyedStyle);
            SliderRange.ForShape(SliderPrefs.Range, row.FrameMin, row.FrameMax, out float min, out float max);

            if (!_editing)
            {
                Event e = Event.current;
                if (e.type == EventType.MouseDown && e.button == 0 && e.mousePosition.x >= slider.x && r.Contains(e.mousePosition))
                    SetStatus(_readOnly ? "This clip cannot be changed (it is inside a model file, or read-only)." : "Press Edit Clip to change the clip's values.", false);
                using (new EditorGUI.DisabledScope(true))
                {
                    SliderGui.TickSlider(SliderGui.Middle(slider, SliderGui.LineHeight), value, min, max, SliderPrefs.Snap);
                    EditorGUI.FloatField(SliderGui.Middle(field, SliderGui.LineHeight), value);
                }
                return;
            }

            Color was = GUI.color;
            Color bg = GUI.backgroundColor;
            if (!keyed) GUI.color = new Color(was.r, was.g, was.b, 0.5f);
            else GUI.backgroundColor = KeyedTint;
            EditorGUI.BeginChangeCheck();
            float raw = SliderGui.TickSlider(SliderGui.Middle(slider, SliderGui.LineHeight), value, min, max, SliderPrefs.Snap);
            if (EditorGUI.EndChangeCheck())
            {
                float snapped = ShapeSnap.Apply(raw, min, max, ShapeSnap.Effective(SliderPrefs.Snap, EditorGUI.actionKey));
                if (!keyed || !snapped.Equals(value)) Key(row.Name, snapped, drag: true, meshOnly: false);
            }
            GUI.color = was;
            if (keyed)
            {
                EditorGUI.BeginChangeCheck();
                float typed = EditorGUI.DelayedFloatField(SliderGui.Middle(field, SliderGui.LineHeight), value);
                if (EditorGUI.EndChangeCheck()) Key(row.Name, typed, drag: false, meshOnly: false);
            }
            else
            {
                EditorGUI.BeginChangeCheck();
                string typed = EditorGUI.DelayedTextField(SliderGui.Middle(field, SliderGui.LineHeight), string.Empty);
                if (EditorGUI.EndChangeCheck() && ShapeValueText.TryParseNumber(typed, out float v)) Key(row.Name, v, drag: false, meshOnly: false);
            }
            GUI.backgroundColor = bg;
            if (SliderGui.MenuButton(menu, "More actions for this shape")) RowMenu(row, keyed);
        }

        void RowMenu(ShapeRow row, bool keyed)
        {
            var menu = new GenericMenu();
            if (keyed) menu.AddItem(new GUIContent("Remove from Clip"), false, () => Remove(new[] { row.Name }));
            else menu.AddDisabledItem(new GUIContent("Remove from Clip"));
            menu.ShowAsContext();
        }

        void DrawFoot(Rect r, List<ShapeRow> shown)
        {
            Rect copy = new Rect(r.x, r.y, 64f, r.height);
            if (GUI.Button(copy, new GUIContent("Copy", "Copy the shown values (the ticked ones) by name, as text.")))
                CopyShown(shown);
            if (_editing)
            {
                Rect paste = new Rect(r.xMax - 64f, r.y, 64f, r.height);
                if (EditorGUI.DropdownButton(paste, new GUIContent("Paste", "Paste values into " + _clip.name + ": this mesh's keys only."), FocusType.Passive))
                    PasteMenu(paste, shown);
                return;
            }
            var take = Ticked(shown);
            string label = "Paste " + take.Count + " onto " + _mesh.name;
            float w = Mathf.Max(120f, SliderGui.Width(GUI.skin.button, label) + 16f);
            Rect go = new Rect(r.xMax - w, r.y, w, r.height);
            using (new EditorGUI.DisabledScope(take.Count == 0))
            {
                Color bg = GUI.backgroundColor;
                GUI.backgroundColor = SliderGui.ToggleOnTint;
                if (GUI.Button(go, new GUIContent(label, "Set these values on " + _mesh.name + " only (synced meshes are left as they are). One Undo step.")))
                    PasteOntoMesh(take);
                GUI.backgroundColor = bg;
            }
        }

        List<ShapeRow> Ticked(List<ShapeRow> shown)
        {
            var list = new List<ShapeRow>();
            foreach (var row in shown) if (Keyed(row.Name) && !_unticked.Contains(row.Name)) list.Add(row);
            return list;
        }

        // ── Actions ──

        void StartEditing()
        {
            if (_readOnly) return;
            _editing = true;
            _allFrames = !ClipShapes.AnyChanges(_clip);
            UpdatePreview();
        }

        void EndEditing()
        {
            EndDrag();
            _editing = false;
            UpdatePreview();
            SetStatus("Done: " + _clip.name + " keeps every change.", false);
        }

        void Key(string shape, float value, bool drag, bool meshOnly)
        {
            if (_clip == null || _readOnly) return;
            if (drag) { if (_dragGroup < 0) _dragGroup = ShapeChanges.BeginUndo("Edit Clip"); }
            int group = drag ? -1 : ShapeChanges.BeginUndo("Edit Clip");
            var edits = ClipTransfer.EditsFor(_table.Find(shape), value, _meshPath, _pathRoot, meshOnly);
            ClipShapes.Write(_clip, edits, Time, _allFrames);
            if (group >= 0) ShapeChanges.EndUndo(group);
            _values[shape] = value;
            _dirty = true;
            ClipPreview.Resample();
            Repaint();
        }

        void Remove(IReadOnlyList<string> shapes)
        {
            var gone = new List<(string, string)>();
            foreach (string s in shapes)
                foreach (var e in ClipTransfer.EditsFor(_table.Find(s), 0f, _meshPath, _pathRoot, false))
                    gone.Add((e.Path, e.Shape));
            int group = ShapeChanges.BeginUndo("Remove from Clip");
            int n = ClipShapes.Remove(_clip, gone);
            ShapeChanges.EndUndo(group);
            _dirty = true;
            ClipPreview.Restart();
            SetStatus(n == 0 ? "Nothing to remove." : "Removed " + string.Join(", ", shapes) + " from " + _clip.name + ".", false);
        }

        void EndDrag()
        {
            if (_dragGroup < 0) return;
            ShapeChanges.EndUndo(_dragGroup);
            _dragGroup = -1;
        }

        void CopyShown(List<ShapeRow> shown)
        {
            var entries = new List<ShapeValueText.Entry>();
            foreach (var row in shown)
                if (Keyed(row.Name) && (_editing || !_unticked.Contains(row.Name))) entries.Add(new ShapeValueText.Entry(row.Name, _values[row.Name]));
            EditorGUIUtility.systemCopyBuffer = ShapeValueText.Write(entries, Source());
            SetStatus("Copied " + entries.Count + (entries.Count == 1 ? " shape value" : " shape values") + " from " + Source() + ".", false);
        }

        string Source() => _keyTimes.Count > 1 ? _clip.name + ", frame " + (_frame + 1) + " of " + _keyTimes.Count : _clip.name;

        void PasteOntoMesh(List<ShapeRow> rows)
        {
            var values = new List<KeyValuePair<string, float>>();
            foreach (var row in rows) values.Add(new KeyValuePair<string, float>(row.Name, _values[row.Name]));
            var report = ClipTransfer.PasteOntoMesh(_table, values, Source());
            string text = "Pasted " + report.RowsSet + (report.RowsSet == 1 ? " value" : " values") + " from " + Source() + " onto " + _mesh.name +
                          (_synced.Count > 0 ? " (synced meshes are left as they are)." : ".");
            if (report.Driven > 0) text += " " + report.Driven + " left to Modular Avatar's Blendshape Sync.";
            text += ShapePanel.Refused(report.Animated);
            if (report.OutsideRecording.Count > 0) text += " " + _mesh.name + " is outside the object the Animation window records, so it was not changed.";
            SetStatus(text, report.Animated > 0 || report.OutsideRecording.Count > 0);
            // The preview ended so the result shows on the avatar; the eye stays as the user set it for the next clip.
            Repaint();
        }

        void PasteMenu(Rect from, List<ShapeRow> shown)
        {
            var read = ShapeValueText.Read(EditorGUIUtility.systemCopyBuffer);
            var menu = new GenericMenu();
            if (read.Entries.Count == 0 || read.FormatNumber > ShapeValueText.Format)
            {
                menu.AddDisabledItem(new GUIContent("The clipboard has no shape values"));
                menu.DropDown(from);
                return;
            }
            menu.AddDisabledItem(new GUIContent("Clipboard: " + read.Entries.Count + " values" +
                                                (read.Source.Length > 0 ? " from " + read.Source.Replace('/', '∕') : string.Empty)));
            menu.AddSeparator(string.Empty);
            menu.AddItem(new GUIContent("Paste and Replace Values"), false, () => PasteIntoClip(read, false, null));
            menu.AddItem(new GUIContent("Paste and Add to Values"), false, () => PasteIntoClip(read, true, null));
            if (!string.IsNullOrWhiteSpace(_shapeSearch) || _nonZero)
            {
                var only = new HashSet<string>();
                foreach (var row in shown) only.Add(row.Name);
                menu.AddSeparator(string.Empty);
                menu.AddItem(new GUIContent("Paste and Replace Shown Values Only"), false, () => PasteIntoClip(read, false, only));
                menu.AddItem(new GUIContent("Paste and Add to Shown Values Only"), false, () => PasteIntoClip(read, true, only));
            }
            menu.DropDown(from);
        }

        void PasteIntoClip(ShapeValueText.ReadResult read, bool add, HashSet<string> only)
        {
            int group = ShapeChanges.BeginUndo(add ? "Add Shape Values to Clip" : "Paste Shape Values into Clip");
            var edits = new List<ClipShapes.Edit>();
            var missing = new List<string>();
            foreach (var e in read.Entries)
            {
                ShapeRow row = _table.Find(e.Name);
                if (row == null) { missing.Add(e.Name); continue; }
                if (only != null && !only.Contains(e.Name)) continue;
                float v = add && Keyed(e.Name) ? _values[e.Name] + e.Value : e.Value;
                edits.AddRange(ClipTransfer.EditsFor(row, v, _meshPath, _pathRoot, meshOnly: true));
            }
            int n = ClipShapes.Write(_clip, edits, Time, _allFrames, add ? "Add Shape Values to Clip" : "Paste Shape Values into Clip");
            ShapeChanges.EndUndo(group);
            _dirty = true;
            ClipPreview.Resample();
            string text = (add ? "Added " : "Pasted ") + n + (n == 1 ? " value" : " values") + " into " + _clip.name + " (" + _mesh.name + "'s keys only).";
            if (missing.Count > 0)
            {
                text += " " + missing.Count + (missing.Count == 1 ? " name" : " names") + " not found (listed in the Console).";
                Debug.Log(MenuPaths.LogPrefix + "Pasted into " + _clip.name + "; these copied names have no shape on " + _mesh.name + ": " + string.Join(", ", missing));
            }
            SetStatus(text, missing.Count > 0);
        }

        /// <summary>
        /// Saves the keys as a clip the user names (<see cref="ClipSave"/>); the clip then opens here. The keys were read
        /// when the menu opened, from the meshes' own values.
        /// </summary>
        void SaveAsClip(List<(string path, string shape, float value)> keys, string what, List<string> missing, int leftOut)
        {
            AnimationClip clip = ClipSave.Ask(_mesh.name + " Shapes", what, new[] { _mesh }, _avatar, keys, out string text);
            if (clip == null) return;
            _dirty = true;
            _entriesDirty = true;
            Rebuild();
            // Saved over the clip shown here: show its new content.
            if (clip == _clip) { _editing = false; _unticked.Clear(); UpdatePreview(); }
            else Choose(clip);
            int left = missing != null ? missing.Count : 0;
            SetStatus(text + ClipSave.LeftOutText(leftOut) + (left > 0 ? " " + left + (left == 1 ? " name is" : " names are") + " not on this mesh." : ""), left > 0);
        }

        void HandleDrop(Rect r)
        {
            Event e = Event.current;
            if (e.type != EventType.DragUpdated && e.type != EventType.DragPerform) return;
            if (!r.Contains(e.mousePosition)) return;
            AnimationClip clip = DraggedClip();
            if (clip == null) return;
            DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
            if (e.type == EventType.DragPerform)
            {
                DragAndDrop.AcceptDrag();
                Choose(clip);
            }
            e.Use();
        }

        /// <summary>The one clip being dragged, or null (several, or something else).</summary>
        internal static AnimationClip DraggedClip()
        {
            Object[] objects = DragAndDrop.objectReferences;
            return objects != null && objects.Length == 1 ? objects[0] as AnimationClip : null;
        }

        void SetStatus(string text, bool warns)
        {
            _status = text;
            _statusWarns = warns;
            Repaint();
        }

        // ── Look ──

        static Texture _clipIcon;
        static Texture ClipIcon => _clipIcon ??= EditorGUIUtility.ObjectContent(null, typeof(AnimationClip)).image;
        static Texture RecordIcon => EditorGUIUtility.IconContent("Animation.Record").image;
        static Texture PrevIcon => EditorGUIUtility.IconContent("Animation.PrevKey").image;
        static Texture NextIcon => EditorGUIUtility.IconContent("Animation.NextKey").image;
        static Texture EyeOn => EditorGUIUtility.IconContent("animationvisibilitytoggleon").image;
        static Texture EyeOff => EditorGUIUtility.IconContent("animationvisibilitytoggleoff").image;

        /// <summary>The editing caption: Unity's recording red, as the Animation window's while it records.</summary>
        static Color EditFill => EditorGUIUtility.isProSkin ? new Color(0.55f, 0.18f, 0.18f) : new Color(0.93f, 0.62f, 0.62f);
        static Color EditBorder => EditorGUIUtility.isProSkin ? new Color(0.78f, 0.25f, 0.25f) : new Color(0.80f, 0.30f, 0.30f);
        static Color KeyedTint => EditorGUIUtility.isProSkin ? new Color(1f, 0.62f, 0.62f) : new Color(1f, 0.72f, 0.72f);

        static GUIStyle _unkeyed;
        static GUIStyle UnkeyedStyle => _unkeyed ??= new GUIStyle(SliderGui.RowNameStyle)
        {
            fontStyle = FontStyle.Italic, normal = { textColor = SliderGui.DimText }, hover = { textColor = SliderGui.DimText },
        };
    }
}
