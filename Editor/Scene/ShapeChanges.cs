using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BaviShapeSliders
{
    /// <summary>How Paste treats the shapes it names.</summary>
    public enum PasteMode
    {
        /// <summary>Each named shape takes the copied value.</summary>
        Replace = 0,
        /// <summary>The copied value is added to each named shape's value.</summary>
        Add = 1,
    }

    /// <summary>
    /// Every change the window makes, in one place: a row's value, a paste, matching the meshes that follow.
    /// Each goes through <see cref="ShapeWriter"/> with one value per row for every mesh, and, while the Animation
    /// window records, through <see cref="ShapeRecording"/> so every mesh inside the recorded object is keyed.
    /// </summary>
    public static class ShapeChanges
    {
        /// <summary>What a change left out, for the window's status line.</summary>
        public sealed class Report
        {
            /// <summary>Weights that changed.</summary>
            public int Changed;
            /// <summary>Meshes left alone because they are outside the object the Animation window records.</summary>
            public readonly List<SkinnedMeshRenderer> OutsideRecording = new List<SkinnedMeshRenderer>();
            /// <summary>Paste: copied names with no row here.</summary>
            public readonly List<string> Missing = new List<string>();
            /// <summary>Paste: rows set.</summary>
            public int RowsSet;
            /// <summary>Paste: rows left alone because Modular Avatar's Blendshape Sync drives their shape.</summary>
            public int Driven;
            /// <summary>
            /// Rows left alone because the Animation window previews (without recording) a clip that animates one of
            /// their shapes: the clip would put that shape back while the others kept the new value.
            /// </summary>
            public int Animated;
        }

        /// <summary>Writes one value to every member of a row (only to the selected meshes' with <paramref name="selectedOnly"/>).</summary>
        public static Report SetRow(ShapeRow row, float value, bool selectedOnly = false)
        {
            var writes = new List<(ShapeRow, float)>(1) { (row, value) };
            return SetRows(writes, selectedOnly);
        }

        /// <summary>
        /// Writes each row's value to all of its members, as one change. With <paramref name="selectedOnly"/>, only to the
        /// listed (selected) meshes' shapes: the synced meshes are left as they are (Paste, a targeted change).
        /// </summary>
        public static Report SetRows(IReadOnlyList<(ShapeRow row, float value)> rows, bool selectedOnly = false)
        {
            var report = new Report();
            AnimationWindow recorder = ShapeRecording.RecordingWindow();
            GameObject root = recorder != null ? ShapeRecording.RecordedRoot(recorder) : null;
            bool previewing = recorder == null && AnimationMode.InAnimationMode();

            var writes = new List<ShapeWriter.Write>();
            var inside = new List<ShapeMember>();
            var outside = new List<ShapeMember>();
            foreach (var (row, value) in rows)
            {
                if (row == null || row.LeadDriven || float.IsNaN(value) || float.IsInfinity(value)) continue;
                if (previewing && AnyAnimated(row)) { report.Animated++; continue; }
                inside.Clear(); outside.Clear();
                IReadOnlyList<ShapeMember> members = selectedOnly && row.ListedCount < row.Members.Count
                    ? row.Members.GetRange(0, row.ListedCount) : (IReadOnlyList<ShapeMember>)row.Members;
                if (recorder != null) ShapeRecording.SplitByRoot(members, root, inside, outside);
                else inside.AddRange(members);
                foreach (var m in inside) writes.Add(new ShapeWriter.Write(m, value));
                foreach (var m in outside)
                    if (!report.OutsideRecording.Contains(m.Renderer)) report.OutsideRecording.Add(m.Renderer);
                report.RowsSet++;
            }

            // A value outside 0 to 100 turns Unity's clamp off first, so it shows (ClampGuard: a default, not an option).
            foreach (var w in writes)
                if (SliderRange.OutsideLegacyRange(w.Value)) { ClampGuard.BeforeWriting(w.Value); break; }

            var unchanged = recorder != null ? new List<ShapeMember>() : null;
            report.Changed = ShapeWriter.WriteMany(writes, unchanged);
            if (recorder != null) ShapeRecording.KeyUnchanged(unchanged);
            return report;
        }

        /// <summary>Whether the clip being previewed animates any shape of the row.</summary>
        public static bool AnyAnimated(ShapeRow row)
        {
            foreach (var m in row.Members)
                if (m.IsValid && AnimationMode.IsPropertyAnimated(m.Renderer, m.PropertyPath)) return true;
            return false;
        }

        /// <summary>
        /// Pastes copied values onto the rows with the same names, on the selected meshes only (the owner: a paste is a
        /// targeted change; the synced meshes are left as they are). Replace sets each, Add adds to the row's value (the
        /// lead's, so every selected mesh of the row ends equal). Names with no row are listed in the report.
        /// <paramref name="only"/>, when given, limits the paste to the rows it accepts (the rows shown).
        /// </summary>
        public static Report Paste(ShapeTable table, ShapeValueText.ReadResult values, PasteMode mode,
            System.Func<ShapeRow, bool> only = null)
        {
            // Every row of the name: with each mesh listed apart (sync off), each mesh has its own.
            var byName = new Dictionary<string, List<ShapeRow>>();
            foreach (var row in table.Rows)
            {
                if (!byName.TryGetValue(row.Name, out var list)) byName[row.Name] = list = new List<ShapeRow>(1);
                list.Add(row);
            }
            var rows = new List<(ShapeRow, float)>();
            var missing = new List<string>();
            int driven = 0;
            foreach (var e in values.Entries)
            {
                bool any = false;
                if (byName.TryGetValue(e.Name, out var named))
                    foreach (var row in named)
                    {
                        if (only != null && !only(row)) continue;
                        any = true;
                        if (row.LeadDriven) { driven++; continue; }
                        float v = mode == PasteMode.Add ? row.Value + e.Value : e.Value;
                        rows.Add((row, v));
                    }
                if (!any) missing.Add(e.Name);
            }
            Report report = SetRows(rows, selectedOnly: true);   // the owner: a paste targets the selected meshes, not the synced ones
            report.Missing.AddRange(missing);
            report.Driven = driven;
            return report;
        }

        /// <summary>The rows' values as copy entries, in row order. Separators that move nothing are left out.</summary>
        public static List<ShapeValueText.Entry> Copy(IEnumerable<ShapeRow> rows, bool nonZeroOnly)
        {
            var list = new List<ShapeValueText.Entry>();
            var seen = new HashSet<string>();
            foreach (var row in rows)
            {
                if (row.IsMarker && !row.MarkerMoves) continue;
                float v = row.Value;
                if (nonZeroOnly && v == 0f) continue;
                if (!seen.Add(row.Name)) continue;
                list.Add(new ShapeValueText.Entry(row.Name, v));
            }
            return list;
        }

        /// <summary>Sets every following mesh to its row's lead value, for the rows that differ.</summary>
        public static Report MatchFollowers(ShapeTable table)
        {
            var rows = new List<(ShapeRow, float)>();
            foreach (var row in table.Rows)
                if (row.IsMixed && !row.LeadDriven) rows.Add((row, row.Value));
            return SetRows(rows);
        }

        /// <summary>One undo step for a change: its name, and the group a drag's events collapse into.</summary>
        public static int BeginUndo(string name)
        {
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName(name);
            return Undo.GetCurrentGroup();
        }

        public static void EndUndo(int group)
        {
            if (group >= 0) Undo.CollapseUndoOperations(group);
        }
    }
}
