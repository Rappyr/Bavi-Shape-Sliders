using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BaviShapeSliders
{
    internal sealed partial class ShapePanel
    {
        static readonly GUIContent CopyContent = new GUIContent("Copy", "Copy shape values by name, as text.");
        static readonly GUIContent PasteContent = new GUIContent("Paste", "Paste shape values by name onto these shapes.");
        static readonly GUIContent MatchContent = new GUIContent("Match Meshes",
            "Set every synced mesh to this mesh's value, for each shape that differs.");

        const float ClipsWidth = 70f;
        static GUIContent _clipsContent;
        /// <summary>The Clips window's button (design B, Docs/clips.md): the clip icon, as the window's tab.</summary>
        static GUIContent ClipsContent => _clipsContent ??= new GUIContent(" Clips…",
            EditorGUIUtility.ObjectContent(null, typeof(AnimationClip)).image,
            "Take values from an animation clip, or edit one. A clip dropped on this list opens it there.");
        static GUIContent _clipsShort;
        static GUIContent ClipsShort => _clipsShort ??= new GUIContent(ClipsContent.image, ClipsContent.tooltip);
        static readonly GUIContent SaveClipContent = new GUIContent("Save as Clip",
            "Save these shape values as an animation clip: one key at frame 0, on this mesh and each synced mesh with the shape.");

        int _mixedCount;

        /// <summary>Under the list: what happens (when there is something to say), then Match Meshes, Clips…, Save as Clip, Copy and Paste.</summary>
        void DrawFoot()
        {
            if (Event.current.type == EventType.Layout) _mixedCount = _table.CountMixed();
            Status(_mixedCount, out string text, out bool warns);
            if (!string.IsNullOrEmpty(text))
            {
                GUIStyle style = new GUIStyle(warns ? SliderGui.WarningMiniStyle : SliderGui.DimMiniStyle) { wordWrap = true };
                Rect line = EditorGUI.IndentedRect(EditorGUILayout.GetControlRect(false,
                    style.CalcHeight(new GUIContent(text), Mathf.Max(100f, _layoutWidth))));
                GUI.Label(line, text, style);
            }

            // Decided from the last repaint's width, so every pass of a frame lays out the same rows. Too narrow: Match
            // Meshes takes a row above, then Clips… shows its icon only.
            const float bw = 64f;
            float width = _layoutWidth > 0f ? _layoutWidth : EditorGUIUtility.currentViewWidth - 60f;
            float saveW = SliderGui.Width(EditorStyles.miniPullDown, SaveClipContent.text) + 6f;
            float matchW = SliderGui.Width(GUI.skin.button, MatchContent.text) + 12f;
            float rest = saveW + bw * 2f + 12f;
            bool shortClips = width < rest + ClipsWidth;
            float clipsW = shortClips ? 28f : ClipsWidth;
            bool matchAbove = _mixedCount > 0 && width < rest + clipsW + matchW + 8f;
            if (matchAbove)
            {
                Rect above = EditorGUI.IndentedRect(EditorGUILayout.GetControlRect());
                if (GUI.Button(new Rect(above.x, above.y, Mathf.Min(matchW, above.width), above.height), MatchContent)) MatchMeshes();
            }

            Rect r = EditorGUI.IndentedRect(EditorGUILayout.GetControlRect());
            float x = r.xMax;
            Rect paste = new Rect(x - bw, r.y, bw, r.height); x = paste.x - 4f;
            Rect copy = new Rect(x - bw, r.y, bw, r.height); x = copy.x - 4f;
            Rect save = new Rect(x - saveW, r.y, saveW, r.height); x = save.x - 4f;
            Rect clips = new Rect(x - clipsW, r.y, clipsW, r.height);
            if (GUI.Button(clips, shortClips ? ClipsShort : ClipsContent) && _table.Listed.Count > 0) ClipsWindow.Open(_table.Listed[0]);
            if (EditorGUI.DropdownButton(save, SaveClipContent, FocusType.Passive)) ShowSaveClipMenu(save);
            if (EditorGUI.DropdownButton(copy, CopyContent, FocusType.Passive)) ShowCopyMenu(copy);
            if (EditorGUI.DropdownButton(paste, PasteContent, FocusType.Passive)) ShowPasteMenu(paste);
            if (_mixedCount > 0 && !matchAbove && GUI.Button(new Rect(r.x, r.y, matchW, r.height), MatchContent)) MatchMeshes();
        }

        /// <summary>The foot's line: the last action's result, else recording, else meshes that differ, else nothing.</summary>
        void Status(int mixed, out string text, out bool warns)
        {
            if (_status != null) { text = _status; warns = _statusWarns; return; }
            foreach (var mesh in _table.Listed)
                if (ClipPreview.Shows(mesh))
                {
                    text = "Showing " + ClipPreview.Clip.name + " from the Clips window: these are the clip's values, not the mesh's.";
                    warns = false;
                    return;
                }
            if (_recording)
            {
                string root = _recordRoot != null ? _recordRoot.name : "the animated object";
                var outside = OutsideRecordedRoot();
                if (outside.Count > 0)
                {
                    text = "Recording into " + root + ": " + NameList(outside) + (outside.Count == 1 ? " is" : " are") +
                           " outside it, so not changed.";
                    warns = true;
                    return;
                }
                text = "Recording into " + root + ": every synced mesh is keyed.";
                warns = false;
                return;
            }
            if (mixed > 0)
            {
                text = mixed == 1 ? "1 shape differs between meshes." : mixed + " shapes differ between meshes.";
                warns = true;
                return;
            }
            text = null;
            warns = false;
        }

        List<SkinnedMeshRenderer> OutsideRecordedRoot()
        {
            var list = new List<SkinnedMeshRenderer>();
            if (_recordRoot == null) return list;
            foreach (var r in _table.Listed) if (!ShapeRecording.IsUnder(r.transform, _recordRoot)) list.Add(r);
            foreach (var r in _table.Followers)
                if (_shared.ContainsKey(r) && !ShapeRecording.IsUnder(r.transform, _recordRoot)) list.Add(r);
            return list;
        }

        static string NameList(List<SkinnedMeshRenderer> list)
        {
            if (list.Count == 1) return list[0].name;
            if (list.Count == 2) return list[0].name + " and " + list[1].name;
            return list[0].name + ", " + list[1].name + " and " + (list.Count - 2) + " more";
        }

        // ── Save as Clip ──

        /// <summary>A clip's paths start at one avatar: meshes of two avatars cannot be in one clip.</summary>
        bool SelectedInOneAvatar()
        {
            foreach (var r in _table.Listed) if (_root == null || !r.transform.IsChildOf(_root)) return false;
            return true;
        }

        void ShowSaveClipMenu(Rect from)
        {
            var menu = new GenericMenu();
            if (!SelectedInOneAvatar())
            {
                menu.AddDisabledItem(new GUIContent("Save as Clip (select meshes of one avatar)"));
                menu.DropDown(from);
                return;
            }
            string mesh = _table.Listed.Count == 1 ? _table.Listed[0].name : _table.Listed.Count + " meshes";
            string file = (_table.Listed.Count == 1 ? _table.Listed[0].name : _root.name) + " Shapes";
            ClipPreview.WithOwnValues(() =>   // once for all the items: a clip that shows ends and starts again only once
            {
                Add("Non-Zero Values…", _table.Rows, true, "the non-zero values of ", "every shape is at 0");
                Add("All Values…", _table.Rows, false, "every value of ", "no shape");
                if (_model.Filtering) Add("Shown Values…", new List<ShapeRow>(_model.ShownRows), false, "the shown values of ", "no shape is shown");
                else menu.AddDisabledItem(new GUIContent("Shown Values… (search or filter first)"));
            });
            menu.DropDown(from);

            void Add(string label, IReadOnlyList<ShapeRow> rows, bool nonZeroOnly, string what, string whyNone)
            {
                var keys = ClipTransfer.KeysOf(rows, _root, nonZeroOnly);
                int leftOut = ClipSave.LeftOutCount(ClipTransfer.KeysOf(rows, _root, nonZeroOnly, withLeftOut: true), keys);
                ClipSave.AddItem(menu, label, keys, leftOut > 0 ? ClipSave.AllLeftOut : whyNone,
                    () => SaveAsClip(keys, file, what + mesh, leftOut));
            }
        }

        void SaveAsClip(IReadOnlyList<(string path, string shape, float value)> keys, string file, string what, int leftOut = 0)
        {
            if (ClipSave.Ask(file, what, _table.Listed, _root, keys, out string text) == null) return;
            // While the Clips window shows a clip, the list shows its values: say which were saved.
            bool shown = false;
            foreach (var mesh in _table.Listed) shown |= ClipPreview.Shows(mesh);
            SetStatus(text + ClipSave.LeftOutText(leftOut) + (shown ? " The mesh's values were saved, not those shown from " + ClipPreview.Clip.name + "." : string.Empty), false);
        }

        // ── Copy and Paste ──

        /// <summary>
        /// With several meshes listed apart (sync off), one name can have several values, which one list of names cannot
        /// hold: Copy waits for one mesh to be selected.
        /// </summary>
        bool CopyIsAmbiguous => !_table.Sync && _table.Listed.Count > 1;

        void ShowCopyMenu(Rect from)
        {
            var menu = new GenericMenu();
            if (CopyIsAmbiguous)
            {
                menu.AddDisabledItem(new GUIContent("Copy All Values (select one mesh, or turn on sync by name)"));
                menu.DropDown(from);
                return;
            }
            menu.AddItem(new GUIContent("Copy All Values"), false, () => CopyValues(_table.Rows, false, "every"));
            menu.AddItem(new GUIContent("Copy Non-Zero Values"), false, () => CopyValues(_table.Rows, true, "the non-zero"));
            if (_model.Filtering)
                menu.AddItem(new GUIContent("Copy Shown Values"), false, () => CopyValues(new List<ShapeRow>(_model.ShownRows), false, "the shown"));
            else menu.AddDisabledItem(new GUIContent("Copy Shown Values (search or filter first)"));
            menu.DropDown(from);
        }

        void CopyValues(IEnumerable<ShapeRow> rows, bool nonZeroOnly, string which)
        {
            var entries = ShapeChanges.Copy(rows, nonZeroOnly);
            EditorGUIUtility.systemCopyBuffer = ShapeValueText.Write(entries, SourceName());
            SetStatus("Copied " + entries.Count + (entries.Count == 1 ? " shape value" : " shape values") + " (" + which + " of " +
                      SourceName() + ").", false);
        }

        void ShowPasteMenu(Rect from)
        {
            var read = ShapeValueText.Read(EditorGUIUtility.systemCopyBuffer);
            var menu = new GenericMenu();
            if (read.FormatNumber > ShapeValueText.Format)
            {
                menu.AddDisabledItem(new GUIContent("The clipboard's values are of a newer format (update this package)"));
                menu.DropDown(from);
                return;
            }
            if (read.Entries.Count == 0)
            {
                menu.AddDisabledItem(new GUIContent("The clipboard has no shape values"));
                menu.DropDown(from);
                return;
            }
            string what = read.Entries.Count + (read.Entries.Count == 1 ? " value" : " values") +
                          (read.Source.Length > 0 ? " from " + read.Source.Replace('/', '∕') : string.Empty);
            menu.AddDisabledItem(new GUIContent("Clipboard: " + what));
            menu.AddSeparator(string.Empty);
            menu.AddItem(new GUIContent("Paste and Replace Values"), false, () => PasteValues(read, PasteMode.Replace, false));
            menu.AddItem(new GUIContent("Paste and Add to Values"), false, () => PasteValues(read, PasteMode.Add, false));
            if (_model.Filtering)
            {
                menu.AddSeparator(string.Empty);
                menu.AddItem(new GUIContent("Paste and Replace Shown Values Only"), false, () => PasteValues(read, PasteMode.Replace, true));
                menu.AddItem(new GUIContent("Paste and Add to Shown Values Only"), false, () => PasteValues(read, PasteMode.Add, true));
            }
            menu.DropDown(from);
        }

        void PasteValues(ShapeValueText.ReadResult read, PasteMode mode, bool shownOnly)
        {
            HashSet<ShapeRow> shown = shownOnly ? new HashSet<ShapeRow>(_model.ShownRows) : null;
            int group = ShapeChanges.BeginUndo(mode == PasteMode.Replace ? "Paste Shape Values" : "Add Shape Values");
            var report = ShapeChanges.Paste(_table, read, mode, shown != null ? (System.Func<ShapeRow, bool>)shown.Contains : null);
            ShapeChanges.EndUndo(group);

            string text = (mode == PasteMode.Replace ? "Pasted " : "Added ") + report.RowsSet +
                          (report.RowsSet == 1 ? " shape value" : " shape values") + " onto " + SourceName() +
                          (SliderPrefs.Sync && _shared.Count > 0 ? " (only the selected; synced meshes are left as they are)." : ".");
            if (report.Missing.Count > 0)
            {
                text += " " + report.Missing.Count + (report.Missing.Count == 1 ? " name" : " names") + " not found (listed in the Console).";
                Debug.Log(MenuPaths.LogPrefix + "Pasted onto " + SourceName() + "; these copied names have no shape here: " +
                          string.Join(", ", report.Missing));
            }
            if (report.Driven > 0)
                text += " " + report.Driven + (report.Driven == 1 ? " shape is" : " shapes are") + " left to Modular Avatar's Blendshape Sync.";
            if (report.Animated > 0)
                text += " " + report.Animated + (report.Animated == 1 ? " shape is" : " shapes are") +
                        (ClipPreview.Active
                            ? " shown from a clip by the Clips window: turn off its preview, or press Done, to change them."
                            : " animated by the clip being previewed: turn on recording to change them.");
            SetStatus(text, report.Missing.Count > 0 || report.Animated > 0);
        }

        void MatchMeshes()
        {
            int group = ShapeChanges.BeginUndo("Match Shape Values");
            var report = ShapeChanges.MatchFollowers(_table);
            ShapeChanges.EndUndo(group);
            SetStatus("Set " + report.RowsSet + (report.RowsSet == 1 ? " shape" : " shapes") +
                      " on the synced meshes to this mesh's values." + Refused(report.Animated), report.Animated > 0);
        }

        /// <summary>
        /// What a change left alone because a clip is being previewed (its shapes would go back when the preview ends):
        /// empty, or a sentence starting with a space.
        /// </summary>
        internal static string Refused(int animated)
        {
            if (animated == 0) return string.Empty;
            string n = animated == 1 ? " 1 shape is" : " " + animated + " shapes are";
            return ClipPreview.Active
                ? n + " shown from a clip by the Clips window: turn off its preview, or press Done, to change " + (animated == 1 ? "it." : "them.")
                : n + " animated by the clip being previewed: turn on recording to change " + (animated == 1 ? "it." : "them.");
        }

        // ── Menus ──

        void ShowRowMenu(ShapeRow row)
        {
            var menu = new GenericMenu();
            bool driven = row.LeadDriven;
            void Set(float v)
            {
                int group = ShapeChanges.BeginUndo("Set Shape Value");
                var report = ShapeChanges.SetRow(row, v);
                ShapeChanges.EndUndo(group);
                if (report.Animated > 0) SetStatus(Refused(report.Animated).TrimStart(), true);
            }
            void SetSelectedOnly(float v)
            {
                int group = ShapeChanges.BeginUndo("Paste Shape Value");
                var report = ShapeChanges.SetRow(row, v, selectedOnly: true);
                ShapeChanges.EndUndo(group);
                if (report.Animated > 0) SetStatus(Refused(report.Animated).TrimStart(), true);
            }
            if (driven)
            {
                menu.AddDisabledItem(new GUIContent("Set to 0 (Blendshape Sync drives it)"));
                menu.AddDisabledItem(new GUIContent("Set to 100 (Blendshape Sync drives it)"));
            }
            else
            {
                menu.AddItem(new GUIContent("Set to 0"), false, () => Set(0f));
                menu.AddItem(new GUIContent("Set to 100"), false, () => Set(100f));
                if (row.FrameMax > 100f) menu.AddItem(new GUIContent("Set to " + row.FrameMax.ToString("0.###")), false, () => Set(row.FrameMax));
            }
            menu.AddSeparator(string.Empty);
            menu.AddItem(new GUIContent("Copy Value"), false, () =>
            {
                EditorGUIUtility.systemCopyBuffer = ShapeValueText.Write(new[] { new ShapeValueText.Entry(row.Name, row.Value) }, SourceName());
                SetStatus("Copied the value of " + row.Name + ".", false);
            });
            var read = ShapeValueText.Read(EditorGUIUtility.systemCopyBuffer);
            float? pasted = null;
            foreach (var e in read.Entries) if (e.Name == row.Name) pasted = e.Value;
            if (pasted == null && read.Entries.Count == 1) pasted = read.Entries[0].Value;
            if (pasted != null && !driven && read.FormatNumber <= ShapeValueText.Format)
            {
                float v = pasted.Value;
                menu.AddItem(new GUIContent("Paste Value (" + v.ToString("0.###") + ")"), false, () => SetSelectedOnly(v));
            }
            else menu.AddDisabledItem(new GUIContent("Paste Value"));
            bool separator = ShapeTable.IsEmptySeparator(row);   // a plain row while the list shows no categories
            if (separator) menu.AddDisabledItem(new GUIContent("Save as Clip… (a separator, it moves nothing)"));
            else if (driven) menu.AddDisabledItem(new GUIContent("Save as Clip… (Blendshape Sync drives it)"));
            else if (SelectedInOneAvatar())
                menu.AddItem(new GUIContent("Save as Clip…"), false, () =>
                    SaveAsClip(ClipTransfer.KeysOf(new[] { row }, _root, false, withLeftOut: true), row.Name, "the value of " + row.Name));
            else menu.AddDisabledItem(new GUIContent("Save as Clip…"));
            if (!separator) menu.AddItem(new GUIContent("Leave Out of Clips"), row.LeftOut, () => LeftOutShapes.Set(new[] { row }, !row.LeftOut));
            if (row.IsMixed && !driven)
            {
                menu.AddSeparator(string.Empty);
                menu.AddItem(new GUIContent("Match Meshes to This Value"), false, () => Set(row.Value));
            }
            if (row.Members.Count > 1)
            {
                menu.AddSeparator(string.Empty);
                menu.AddItem(new GUIContent("Select Meshes With This Shape"), false, () =>
                {
                    var objects = new List<Object>();
                    foreach (var m in row.Members) if (m.Renderer != null) objects.Add(m.Renderer.gameObject);
                    Selection.objects = objects.ToArray();
                });
            }
            menu.ShowAsContext();
        }

        void ShowPanelMenu()
        {
            var menu = new GenericMenu();
            menu.AddItem(new GUIContent(_model.Filtering ? "Set Shown Shapes to 0" : "Set All Shapes to 0"), false, SetShownToZero);
            if (_mixedCount > 0) menu.AddItem(new GUIContent("Match Meshes"), false, MatchMeshes);
            else menu.AddDisabledItem(new GUIContent("Match Meshes (no shape differs)"));
            menu.AddSeparator(string.Empty);
            menu.AddItem(new GUIContent(MenuPaths.DefaultUnityListLabel), false, () => SliderPrefs.PanelOn = false);
            menu.ShowAsContext();
        }

        void SetShownToZero()
        {
            var rows = new List<(ShapeRow, float)>();
            foreach (var row in _model.ShownRows)
                if (!row.LeadDriven && (row.Value != 0f || row.IsMixed)) rows.Add((row, 0f));
            int group = ShapeChanges.BeginUndo("Set Shapes to 0");
            var report = ShapeChanges.SetRows(rows);
            ShapeChanges.EndUndo(group);
            SetStatus("Set " + report.RowsSet + (report.RowsSet == 1 ? " shape" : " shapes") + " to 0." + Refused(report.Animated),
                report.Animated > 0);
        }
    }
}
