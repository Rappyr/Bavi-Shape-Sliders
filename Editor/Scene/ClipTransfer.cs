using System.Collections.Generic;
using UnityEngine;

namespace BaviShapeSliders
{
    /// <summary>
    /// Values between a clip and the meshes, with the panel's rules: Paste onto the mesh writes the selected mesh only
    /// (the owner: a paste is a targeted change), one Undo step, after the preview has ended so the result shows and is
    /// never undone by the preview stopping; an edit in the Clips window keys the mesh and, with Sync by name on, each
    /// synced mesh that has a shape of exactly that name, as recording does.
    /// </summary>
    public static class ClipTransfer
    {
        /// <summary>The values as a paste source (the clipboard's form), in the given order.</summary>
        public static ShapeValueText.ReadResult AsPaste(IEnumerable<KeyValuePair<string, float>> values, string source)
        {
            var read = new ShapeValueText.ReadResult { FormatNumber = ShapeValueText.Format, Source = source ?? string.Empty };
            var seen = new HashSet<string>();
            foreach (var v in values)
                if (seen.Add(v.Key)) read.Entries.Add(new ShapeValueText.Entry(v.Key, v.Value));
            return read;
        }

        /// <summary>
        /// Sets the values on the table's selected meshes (Replace), as one Undo step named "Paste from Clip". The clip's
        /// preview ends first.
        /// </summary>
        public static ShapeChanges.Report PasteOntoMesh(ShapeTable table, IEnumerable<KeyValuePair<string, float>> values, string source)
        {
            ClipPreview.Stop();
            int group = ShapeChanges.BeginUndo("Paste from Clip");
            var report = ShapeChanges.Paste(table, AsPaste(values, source), PasteMode.Replace);
            ShapeChanges.EndUndo(group);
            return report;
        }

        /// <summary>
        /// Save as Clip: the rows' keys, paths under the avatar root. Each selected mesh is keyed at its own
        /// value; each synced mesh of a row at the value its slider shows, as recording does. With
        /// <paramref name="nonZeroOnly"/>, a row is left out when its value is 0 on every selected mesh. Separators that move
        /// nothing are left out, as in Copy; so are the rows the user left out of clips (<see cref="ShapeRow.LeftOut"/>), unless
        /// <paramref name="withLeftOut"/> (one shape saved from its menu), and a shape left to Modular Avatar. The clip a preview
        /// shows is never read (<see cref="ClipPreview.WithOwnValues"/>).
        /// </summary>
        public static List<(string path, string shape, float value)> KeysOf(IEnumerable<ShapeRow> rows, Transform avatarRoot, bool nonZeroOnly,
            bool withLeftOut = false)
        {
            var keys = new List<(string, string, float)>();
            ClipPreview.WithOwnValues(() =>
            {
                foreach (var row in rows)
                {
                    if (row.LeadDriven || (row.LeftOut && !withLeftOut)) continue;
                    if (ShapeTable.IsEmptySeparator(row)) continue;
                    if (nonZeroOnly)
                    {
                        bool any = false;
                        for (int i = 0; i < row.ListedCount; i++) any |= Mathf.Abs(row.Members[i].Weight) >= ShapeRow.MixedTolerance;
                        if (!any) continue;
                    }
                    for (int i = 0; i < row.Members.Count; i++)
                    {
                        ShapeMember m = row.Members[i];
                        if (!m.IsValid) continue;
                        keys.Add((ClipShapes.PathOf(avatarRoot, m.Renderer.transform), row.Name, i < row.ListedCount ? m.Weight : row.Value));
                    }
                }
            });
            return keys;
        }

        /// <summary>
        /// Save as Clip from copied values: each value on every mesh of its name's row. Names with no row go to
        /// <paramref name="missing"/>; the rows left out of clips are not saved, unless <paramref name="withLeftOut"/>.
        /// </summary>
        public static List<(string path, string shape, float value)> KeysOf(ShapeTable table, Transform avatarRoot,
            IEnumerable<ShapeValueText.Entry> values, List<string> missing, bool withLeftOut = false)
        {
            var keys = new List<(string, string, float)>();
            foreach (var v in values)
            {
                ShapeRow row = table.Find(v.Name);
                if (row == null) { missing.Add(v.Name); continue; }
                if (row.LeadDriven || (row.LeftOut && !withLeftOut)) continue;
                foreach (var m in row.Members)
                    if (m.IsValid) keys.Add((ClipShapes.PathOf(avatarRoot, m.Renderer.transform), row.Name, v.Value));
            }
            return keys;
        }

        /// <summary>
        /// The keys one change writes: on the row's selected mesh at <paramref name="meshPath"/>, and, unless
        /// <paramref name="meshOnly"/>, on each synced mesh of the row under the same root (its path from there; a mesh outside
        /// an outfit-relative clip's outfit is left out).
        /// A mesh's present value (its own, not the preview's) is kept for the other key frames of a shape new to the clip.
        /// </summary>
        public static List<ClipShapes.Edit> EditsFor(ShapeRow row, float value, string meshPath, Transform pathRoot, bool meshOnly)
        {
            var edits = new List<ClipShapes.Edit>();
            if (row == null) return edits;
            edits.Add(new ClipShapes.Edit(meshPath, row.Name, value, row.Lead.Weight));
            if (meshOnly) return edits;
            for (int i = row.ListedCount; i < row.Members.Count; i++)
            {
                ShapeMember m = row.Members[i];
                // An outfit-relative clip reaches only what is under the outfit: a mesh elsewhere has no path from there.
                if (!m.IsValid || (pathRoot != null && !m.Renderer.transform.IsChildOf(pathRoot))) continue;
                edits.Add(new ClipShapes.Edit(ClipShapes.PathOf(pathRoot, m.Renderer.transform), row.Name, value, m.Weight));
            }
            return edits;
        }
    }
}
