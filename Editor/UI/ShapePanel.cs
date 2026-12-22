using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BaviShapeSliders
{
    /// <summary>
    /// The shape panel in the Skinned Mesh Renderer's inspector, where Unity's BlendShapes list is: the same
    /// "BlendShapes" foldout (it shares Unity's open or closed state; ⋮ at its right while open), and under it, in one
    /// box: sync by name; a row with the search, the filters, Expand All, Collapse All and ⚙ Settings; the shapes in a
    /// list of fixed height that folds by category; and Copy and Paste. Closed, it is one line, as Unity's.
    ///
    /// The list draws only the rows in view, and draws the same controls in every pass of a frame (Layout included):
    /// the table and the lines are rebuilt in the Layout pass only and never under a dragged slider, the list's
    /// height comes from its row count (not from a layout rectangle), and its width for the frame is the last
    /// repaint's. So each control keeps its id while the list scrolls, filters or folds.
    /// </summary>
    internal sealed partial class ShapePanel : System.IDisposable
    {
        readonly Editor _owner;
        ShapeTable _table;
        bool _tableDirty = true;
        readonly ShapeListModel _model = new ShapeListModel();
        List<SkinnedMeshRenderer> _renderers = new List<SkinnedMeshRenderer>();
        readonly Dictionary<SkinnedMeshRenderer, int> _shared = new Dictionary<SkinnedMeshRenderer, int>();
        readonly Dictionary<SkinnedMeshRenderer, int> _driven = new Dictionary<SkinnedMeshRenderer, int>();
        readonly Dictionary<SkinnedMeshRenderer, SerializedObject> _objects = new Dictionary<SkinnedMeshRenderer, SerializedObject>();
        readonly Dictionary<string, int> _sectionIndex = new Dictionary<string, int>();
        Transform _root;

        string _search = string.Empty;
        bool _nonZeroOnly, _sharedOnly;
        float _scroll;
        bool _openWithoutUnity = true;
        int _dragGroup = -1;
        float _layoutWidth = -1f;

        // Folds, per listed set, kept for the editor session (they would be noise in the project).
        static readonly Dictionary<string, HashSet<string>> FoldsBySet = new Dictionary<string, HashSet<string>>();
        HashSet<string> _folds;
        int _foldVersion;

        // Recording, looked up at most four times a second (finding the Animation window has a cost).
        bool _recording;
        GameObject _recordRoot;
        double _recordCheckedAt = -1;

        string _status;
        bool _statusWarns;
        double _statusTime;

        static readonly GUIContent BlendShapesLabel = new GUIContent("BlendShapes",
            "The renderer's blendshapes, with Bavi Shape Sliders: same-named shapes on the avatar's other meshes are synced.");
        static readonly GUIContent SyncLabel = new GUIContent("Sync by name",
            "On: a change also sets the shape of exactly the same name on every synced mesh of the avatar, to the same value.");
        static readonly GUIContent NonZeroContent = new GUIContent("Non-Zero", "Show only shapes whose value is not 0.");
        static readonly GUIContent SharedContent = new GUIContent("Shared", "Show only shapes that several selected meshes have.");
        static readonly GUIContent CategoriesContent = new GUIContent("Categories",
            "Group the shapes under the creator's separator shapes and a VRC category (⚙ Settings says which). Off: one list in the creator's order.");
        static readonly GUIContent ExpandContent = new GUIContent("Expand All", "Open every category.");
        static readonly GUIContent CollapseContent = new GUIContent("Collapse All", "Close every category.");
        static readonly GUIContent ExpandShort = new GUIContent("Expand", "Open every category.");
        static readonly GUIContent CollapseShort = new GUIContent("Collapse", "Close every category.");
        static GUIContent _settingsContent;
        static GUIContent SettingsContent => _settingsContent ??= new GUIContent(EditorGUIUtility.IconContent("_Popup").image, "Settings");

        static GUIStyle _box;
        /// <summary>The box round the panel, under the foldout: Unity's help box, indented as the foldout's children.</summary>
        static GUIStyle Box => _box ??= new GUIStyle(EditorStyles.helpBox)
        {
            margin = new RectOffset(14, 0, 1, 4), padding = new RectOffset(6, 6, 5, 6),
        };

        // Each category's shapes, by its fold key: its clip icon acts on all of them, also while a search shows a few.
        readonly Dictionary<string, List<ShapeRow>> _categoryRows = new Dictionary<string, List<ShapeRow>>();

        public ShapePanel(Editor owner)
        {
            _owner = owner;
            Undo.undoRedoPerformed += Repaint;
            EditorApplication.hierarchyChanged += MarkDirty;
            LeftOutShapes.Changed += LeftOutChanged;
        }

        public void Dispose()
        {
            Undo.undoRedoPerformed -= Repaint;
            EditorApplication.hierarchyChanged -= MarkDirty;
            LeftOutShapes.Changed -= LeftOutChanged;
            if (_dragGroup >= 0) { ShapeChanges.EndUndo(_dragGroup); _dragGroup = -1; }
        }

        void Repaint() => _owner.Repaint();

        void LeftOutChanged()
        {
            if (_table != null) LeftOutShapes.Assign(_table);
            Repaint();
        }

        void MarkDirty()
        {
            _tableDirty = true;
            Repaint();
        }

        /// <summary>The settings pop-up changed something the table depends on (the categories).</summary>
        internal void SettingsChanged() => MarkDirty();

        /// <summary>The inspected renderers whose meshes have shapes.</summary>
        List<SkinnedMeshRenderer> ListedMeshes()
        {
            var list = new List<SkinnedMeshRenderer>();
            foreach (var t in _owner.targets)
                if (t is SkinnedMeshRenderer r && r.sharedMesh != null && r.sharedMesh.blendShapeCount > 0) list.Add(r);
            return list;
        }

        void EnsureTable(List<SkinnedMeshRenderer> listed)
        {
            bool current = _table != null && !_tableDirty && _table.IsCurrent() && SameListed(listed);
            if (current) return;
            if (_table != null && GUIUtility.hotControl != 0) return;                        // never under a dragged slider
            if (_table != null && Event.current.type != EventType.Layout) return;             // the same rows in every pass
            _tableDirty = false;

            // Every mesh of the avatars the inspected renderers are in can be synced.
            var roots = new List<Transform>();
            foreach (var r in listed)
            {
                Transform root = AvatarScope.FindRoot(r.transform);
                if (!roots.Contains(root)) roots.Add(root);
            }
            _root = roots.Count > 0 ? roots[0] : null;
            _renderers = new List<SkinnedMeshRenderer>();
            foreach (var root in roots)
                foreach (var r in AvatarScope.Renderers(root))
                    if (!_renderers.Contains(r)) _renderers.Add(r);

            var followers = new List<SkinnedMeshRenderer>();
            foreach (var r in _renderers) if (!SliderPrefs.IsExcluded(r)) followers.Add(r);
            bool leaveDriven = SliderPrefs.LeaveMaSyncedShapes;
            _table = ShapeTable.Build(listed, followers, SliderPrefs.Sync, r => AvatarScope.PathUnder(_root, r.transform), leaveDriven);
            bool categories = SliderPrefs.ShowCategories;
            _table.AssignCategories(categories && SliderPrefs.SeparatorCategories, categories && SliderPrefs.VrcCategory);
            LeftOutShapes.Assign(_table);
            _categoryRows.Clear();
            foreach (var row in _table.Rows)
                if (row.CategoryId >= 0 && !_categoryRows.ContainsKey(ShapeListModel.FoldKeyOf(row)))
                    _categoryRows[ShapeListModel.FoldKeyOf(row)] = LeftOutShapes.CategoryRows(_table, row.Section, row.CategoryId);
            if (_table.Listed.Count < 2) _sharedOnly = false;

            _shared.Clear();
            _driven.Clear();
            foreach (var r in _renderers)
            {
                int d = leaveDriven ? ExternalSync.DrivenNames(r).Count : 0;
                if (d > 0) _driven[r] = d;
            }
            foreach (var row in _table.Rows)
                for (int i = row.ListedCount; i < row.Members.Count; i++)
                {
                    var r = row.Members[i].Renderer;
                    _shared.TryGetValue(r, out int n);
                    _shared[r] = n + 1;
                }

            _objects.Clear();
            foreach (var r in _table.Listed) _objects[r] = new SerializedObject(r);
            _sectionIndex.Clear();
            for (int i = 0; i < _table.Listed.Count; i++) _sectionIndex[AvatarScope.PathUnder(_root, _table.Listed[i].transform)] = i;

            string setKey = SetKey(listed);
            if (!FoldsBySet.TryGetValue(setKey, out _folds))
            {
                _folds = new HashSet<string>();
                FoldsBySet[setKey] = _folds;
                if (SliderPrefs.StartFolded) StartFolded();
            }
            _foldVersion++;
        }

        bool SameListed(List<SkinnedMeshRenderer> listed)
        {
            if (listed.Count != _table.Listed.Count) return false;
            for (int i = 0; i < listed.Count; i++) if (listed[i] != _table.Listed[i]) return false;
            return true;
        }

        static string SetKey(List<SkinnedMeshRenderer> listed)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var r in listed) sb.Append(r.GetInstanceID()).Append(',');
            return sb.ToString();
        }

        /// <summary>
        /// A long list with categories (a face with hundreds of shapes) opens with its categories folded: its headings
        /// are the overview. A short list, or one without categories, opens as Unity's does.
        /// </summary>
        void StartFolded()
        {
            if (_table.Rows.Count <= 60) return;
            foreach (var row in _table.Rows)
                if (row.CategoryId >= 0) _folds.Add(ShapeListModel.FoldKeyOf(row));
        }

        bool HasFolds()
        {
            foreach (var row in _table.Rows) if (row.CategoryId >= 0 || row.Section != null) return true;
            return false;
        }

        void ExpandAll()
        {
            _folds.Clear();
            _foldVersion++;
            Repaint();
        }

        void CollapseAll()
        {
            foreach (var row in _table.Rows)
            {
                if (row.CategoryId >= 0) _folds.Add(ShapeListModel.FoldKeyOf(row));
                if (row.Section != null) _folds.Add(ShapeListModel.SectionKey(row.Section));
            }
            _foldVersion++;
            Repaint();
        }

        void CheckRecording()
        {
            double now = EditorApplication.timeSinceStartup;
            if (!AnimationMode.InAnimationMode()) { _recording = false; _recordRoot = null; return; }
            if (now - _recordCheckedAt < 0.25) return;
            _recordCheckedAt = now;
            AnimationWindow recorder = ShapeRecording.RecordingWindow();
            _recording = recorder != null;
            _recordRoot = recorder != null ? ShapeRecording.RecordedRoot(recorder) : null;
        }

        // ── Drawing ──

        public void Draw(SerializedProperty weights)
        {
            if (_dragGroup >= 0 && GUIUtility.hotControl == 0)
            {
                ShapeChanges.EndUndo(_dragGroup);
                _dragGroup = -1;
            }
            var listed = ListedMeshes();
            if (listed.Count == 0) return;   // Unity shows no BlendShapes line for a mesh without shapes either
            EnsureTable(listed);
            CheckRecording();
            if (_status != null && EditorApplication.timeSinceStartup - _statusTime > 12.0) _status = null;
            foreach (var so in _objects.Values) so.Update();

            // The foldout line, as Unity's; ⋮ at its right while open.
            Rect header = EditorGUILayout.GetControlRect();
            bool open = weights != null ? weights.isExpanded : _openWithoutUnity;
            Rect foldRect = header;
            if (open)
            {
                Rect menu = new Rect(header.xMax - SliderGui.MenuWidth, header.y, SliderGui.MenuWidth, header.height);
                if (SliderGui.MenuButton(menu, "More actions for the blendshapes")) ShowPanelMenu();
                foldRect.xMax = menu.x - 4f;
            }
            bool nowOpen = EditorGUI.Foldout(foldRect, open, BlendShapesLabel, true);
            if (nowOpen != open)
            {
                if (weights != null) weights.isExpanded = nowOpen;
                else _openWithoutUnity = nowOpen;
            }
            if (!nowOpen) return;

            int indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;
            EditorGUILayout.BeginVertical(Box);
            DrawSyncRow();
            DrawToolbar();
            DrawList();
            DrawFoot();
            EditorGUILayout.EndVertical();
            HandleClipDrop(GUILayoutUtility.GetLastRect());
            EditorGUI.indentLevel = indent;
        }

        /// <summary>A clip dragged from the Project window onto the panel opens the Clips window with it (nothing is written).</summary>
        void HandleClipDrop(Rect box)
        {
            Event e = Event.current;
            if ((e.type != EventType.DragUpdated && e.type != EventType.DragPerform) || !box.Contains(e.mousePosition)) return;
            AnimationClip clip = ClipsWindow.DraggedClip();
            if (clip == null || _table == null || _table.Listed.Count == 0) return;
            DragAndDrop.visualMode = DragAndDropVisualMode.Link;
            if (e.type == EventType.DragPerform)
            {
                DragAndDrop.AcceptDrag();
                SkinnedMeshRenderer mesh = _table.Listed[0];
                EditorApplication.delayCall += () => ClipsWindow.Open(mesh, clip);
            }
            e.Use();
        }

        void DrawSyncRow()
        {
            Rect r = EditorGUILayout.GetControlRect();
            bool sync = SliderPrefs.Sync;
            // The row is tinted by its state, so on and off read at a glance (the owner): blue while on, gray while off.
            SliderGui.Fill(new Rect(r.x - 3f, r.y - 1f, r.width + 6f, r.height + 2f), sync ? SliderGui.SyncOnFill : SliderGui.SyncOffFill);
            Rect control = EditorGUI.PrefixLabel(r, SyncLabel, sync ? EditorStyles.boldLabel : SliderGui.DimLabelStyle);
            bool now = EditorGUI.Toggle(new Rect(control.x, control.y, 16f, control.height), sync);
            if (now != sync) { SliderPrefs.Sync = now; MarkDirty(); }
            Rect follow = new Rect(control.x + 22f, control.y, control.width - 22f, control.height);
            int others = 0, synced = 0;
            foreach (var m in _renderers)
            {
                if (_table.Listed.Contains(m)) continue;
                others++;
                if (_shared.ContainsKey(m)) synced++;
            }
            using (new EditorGUI.DisabledScope(!sync || others == 0))
            {
                string text = !sync ? "no mesh synced"
                    : others == 0 ? "no other mesh has shapes"
                    : synced == 0 ? "no mesh synced" : synced == 1 ? "1 mesh synced" : synced + " meshes synced";
                if (EditorGUI.DropdownButton(follow, new GUIContent(text, "The avatar's other meshes. Untick one to stop syncing it."),
                        FocusType.Passive))
                    PopupWindow.Show(follow, new FollowersPopup(this));
            }
        }

        UnityEditor.IMGUI.Controls.SearchField _searchField;

        /// <summary>The search gets a row of its own when the buttons would leave it less than this.</summary>
        const float LeastSearchWidth = 160f;

        /// <summary>
        /// The row over the list: the search; Non-Zero and Shared (several meshes selected); Categories, Expand All and
        /// Collapse All joined; the Settings button. The same controls in every pass of a frame; when the buttons would leave the
        /// search under <see cref="LeastSearchWidth"/>, the search takes a separate row, with the filters beside it when they do
        /// not fit on the second.
        /// </summary>
        void DrawToolbar()
        {
            GUIStyle mini = EditorStyles.miniButton;
            bool multi = _table.Listed.Count > 1;
            float wGear = 22f;
            float wNonZero = SliderGui.Width(mini, NonZeroContent.text) + 10f;
            float wShared = multi ? SliderGui.Width(mini, SharedContent.text) + 10f : 0f;
            float wCat = SliderGui.Width(mini, CategoriesContent.text) + 10f;
            float wLong = wCat + SliderGui.Width(mini, ExpandContent.text) + SliderGui.Width(mini, CollapseContent.text) + 20f;
            float buttons = wGear + 4f + wLong + 4f + wShared + wNonZero + 4f;
            // Decided from the last repaint's width, so every pass of a frame lays out the same rows.
            float width = _layoutWidth > 0f ? _layoutWidth : EditorGUIUtility.currentViewWidth - 60f;
            bool twoRows = width - buttons < LeastSearchWidth;
            bool shortNames = twoRows && width < wLong + wGear + wShared + wNonZero + 24f;
            GUIContent expand = shortNames ? ExpandShort : ExpandContent, collapse = shortNames ? CollapseShort : CollapseContent;
            float wCollapse = SliderGui.Width(mini, collapse.text) + 10f;
            float wExpand = SliderGui.Width(mini, expand.text) + 10f;

            // Narrower still: the filters sit beside the search, or Categories would cover them.
            bool filtersUp = twoRows && width < wCat + wExpand + wCollapse + wGear + wShared + wNonZero + 8f;

            Rect search;
            Rect r = EditorGUILayout.GetControlRect();
            Rect top = r;
            if (twoRows)
            {
                float filters = filtersUp ? wNonZero + wShared + 4f : 0f;
                search = new Rect(r.x, r.y + 1f, r.width - filters, r.height - 1f);
                r = EditorGUILayout.GetControlRect();
            }
            else search = default;

            float x = r.xMax;
            Rect gear = new Rect(x - wGear, r.y, wGear, r.height); x = gear.x - 4f;
            Rect col = new Rect(x - wCollapse, r.y, wCollapse, r.height); x = col.x;
            Rect exp = new Rect(x - wExpand, r.y, wExpand, r.height); x = exp.x;
            Rect cat = new Rect(x - wCat, r.y, wCat, r.height); x = cat.x - 4f;
            Rect shared, nz;
            if (twoRows)
            {
                // The filters at the left of the second row, the fold buttons and ⚙ at its right.
                nz = new Rect(filtersUp ? top.xMax - wNonZero - wShared : r.x, filtersUp ? top.y : r.y, wNonZero, r.height);
                shared = new Rect(nz.xMax, nz.y, wShared, r.height);
            }
            else
            {
                shared = new Rect(x - wShared, r.y, wShared, r.height); if (multi) x = shared.x;
                nz = new Rect(x - wNonZero, r.y, wNonZero, r.height); x = nz.x - 4f;
                search = new Rect(r.x, r.y + 1f, Mathf.Max(40f, x - r.x), r.height - 1f);
            }

            _searchField ??= new UnityEditor.IMGUI.Controls.SearchField();
            string s = _searchField.OnGUI(search, _search ?? string.Empty);
            if (s != _search) { _search = s; _scroll = 0f; }

            bool nzNow = SliderGui.ToggleButton(nz, _nonZeroOnly, NonZeroContent, multi ? EditorStyles.miniButtonLeft : mini);
            if (nzNow != _nonZeroOnly) { _nonZeroOnly = nzNow; _scroll = 0f; }
            if (multi)
            {
                bool shNow = SliderGui.ToggleButton(shared, _sharedOnly, SharedContent, EditorStyles.miniButtonRight);
                if (shNow != _sharedOnly) { _sharedOnly = shNow; _scroll = 0f; }
            }
            bool categories = SliderPrefs.ShowCategories;
            bool catNow = SliderGui.ToggleButton(cat, categories, CategoriesContent, EditorStyles.miniButtonLeft);
            if (catNow != categories) { SliderPrefs.ShowCategories = catNow; _scroll = 0f; MarkDirty(); }
            using (new EditorGUI.DisabledScope(!HasFolds()))
            {
                if (GUI.Button(SliderGui.Middle(exp, SliderGui.LineHeight), expand, EditorStyles.miniButtonMid)) ExpandAll();
                if (GUI.Button(SliderGui.Middle(col, SliderGui.LineHeight), collapse, EditorStyles.miniButtonRight)) CollapseAll();
            }
            if (GUI.Button(SliderGui.Middle(gear, SliderGui.LineHeight), SettingsContent, EditorStyles.iconButton))
                PopupWindow.Show(gear, new SettingsPopup(this));
        }

        // ── Status ──

        void SetStatus(string text, bool warns)
        {
            _status = text;
            _statusWarns = warns;
            _statusTime = EditorApplication.timeSinceStartup;
            Repaint();
        }

        string SourceName()
        {
            string avatar = _root != null ? _root.name : "?";
            if (_table.Listed.Count == 1) return avatar + " / " + AvatarScope.PathUnder(_root, _table.Listed[0].transform);
            return avatar + " / " + _table.Listed.Count + " meshes";
        }

        // ── For the pop-ups ──

        internal Transform Root => _root;
        internal IReadOnlyList<SkinnedMeshRenderer> OtherMeshes()
        {
            var list = new List<SkinnedMeshRenderer>();
            // Meshes that share shape names first, then the others, each in hierarchy order.
            foreach (var r in _renderers) if (!_table.Listed.Contains(r) && _shared.ContainsKey(r)) list.Add(r);
            foreach (var r in _renderers) if (!_table.Listed.Contains(r) && !_shared.ContainsKey(r)) list.Add(r);
            return list;
        }
        internal int SharedCount(SkinnedMeshRenderer r) => _shared.TryGetValue(r, out int n) ? n : 0;
        internal int DrivenCount(SkinnedMeshRenderer r) => _driven.TryGetValue(r, out int n) ? n : 0;
        internal void FollowersChanged() => MarkDirty();
    }
}
