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

        int _mixedCount;

        /// <summary>Under the list: what happens (when there is something to say), then Match Meshes, Copy and Paste.</summary>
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

            Rect r = EditorGUI.IndentedRect(EditorGUILayout.GetControlRect());
            float x = r.xMax;
            const float bw = 64f;
            Rect paste = new Rect(x - bw, r.y, bw, r.height); x = paste.x - 4f;
            Rect copy = new Rect(x - bw, r.y, bw, r.height); x = copy.x - 4f;
            if (EditorGUI.DropdownButton(copy, CopyContent, FocusType.Passive)) ShowCopyMenu(copy);
            if (EditorGUI.DropdownButton(paste, PasteContent, FocusType.Passive)) ShowPasteMenu(paste);
            if (_mixedCount > 0)
            {
                float mw = SliderGui.Width(GUI.skin.button, MatchContent.text) + 12f;
                if (GUI.Button(new Rect(r.x, r.y, Mathf.Min(mw, x - r.x), r.height), MatchContent)) MatchMeshes();
            }
        }

        /// <summary>The foot's line: the last action's result, else recording, else meshes that differ, else nothing.</summary>
        void Status(int mixed, out string text, out bool warns)
        {
            if (_status != null) { text = _status; warns = _statusWarns; return; }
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
                        " animated by the clip being previewed: turn on recording to change them.";
            SetStatus(text, report.Missing.Count > 0 || report.Animated > 0);
        }

        void MatchMeshes()
        {
            int group = ShapeChanges.BeginUndo("Match Shape Values");
            var report = ShapeChanges.MatchFollowers(_table);
            ShapeChanges.EndUndo(group);
            SetStatus("Set " + report.RowsSet + (report.RowsSet == 1 ? " shape" : " shapes") +
                      " on the synced meshes to this mesh's values.", false);
        }

        // ── Menus ──

        void ShowRowMenu(ShapeRow row)
        {
            var menu = new GenericMenu();
            bool driven = row.LeadDriven;
            void Set(float v)
            {
                int group = ShapeChanges.BeginUndo("Set Shape Value");
                ShapeChanges.SetRow(row, v);
                ShapeChanges.EndUndo(group);
            }
            void SetSelectedOnly(float v)
            {
                int group = ShapeChanges.BeginUndo("Paste Shape Value");
                ShapeChanges.SetRow(row, v, selectedOnly: true);
                ShapeChanges.EndUndo(group);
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
            ShapeChanges.SetRows(rows);
            ShapeChanges.EndUndo(group);
            SetStatus("Set " + rows.Count + (rows.Count == 1 ? " shape" : " shapes") + " to 0.", false);
        }
    }
}
