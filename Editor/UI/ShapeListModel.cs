using System.Collections.Generic;

namespace BaviShapeSliders
{
    /// <summary>
    /// What the list draws, line by line, from a table, the search, the Non-Zero filter and the folds: a mesh's
    /// section line (several meshes listed apart), a category's heading, a shape's row. Every line is one row high,
    /// so the window draws only the lines in view, however long the list.
    ///
    /// A search or the filter shows every match, folded categories too, and a heading only when something under
    /// it is shown; a category whose title matches shows all its shapes.
    /// </summary>
    internal sealed class ShapeListModel
    {
        public enum Kind { Section, Heading, Row }

        public struct Line
        {
            public Kind Kind;
            /// <summary>The shape row (for a heading: its separator shape, or null for a first-word group).</summary>
            public ShapeRow Row;
            public string Title;
            public string FoldKey;
            /// <summary>Indent level: 0, 1 under a heading or section, 2 under both.</summary>
            public int Depth;
            /// <summary>A heading's or section's shape count (the shown ones while filtering).</summary>
            public int Count;
            public bool Folded;
            /// <summary>The section (a listed mesh's title) the line is in, or null.</summary>
            public string Section;
        }

        public readonly List<Line> Lines = new List<Line>();
        /// <summary>Rows shown, in order: what Copy Shown Values and Set Shown Shapes to 0 act on.</summary>
        public readonly List<ShapeRow> ShownRows = new List<ShapeRow>();
        public bool Filtering { get; private set; }

        public static string FoldKeyOf(ShapeRow row) =>
            (row.Section ?? string.Empty) + "#" + row.CategoryId + "#" + (row.Category ?? string.Empty);

        public static string SectionKey(string section) => "section#" + section;

        sealed class Group
        {
            public string Title, FoldKey;
            public ShapeRow Marker;          // null for a first-word group
            public readonly List<ShapeRow> Rows = new List<ShapeRow>();
            public bool TitleMatches;
        }

        public void Build(ShapeTable table, ShapeSearch search, bool nonZeroOnly, ICollection<string> folded, bool sharedOnly = false)
        {
            Lines.Clear();
            ShownRows.Clear();
            Filtering = (search != null && !search.IsEmpty) || nonZeroOnly || sharedOnly;
            _sharedOnly = sharedOnly;
            if (table == null) return;

            int i = 0;
            var rows = table.Rows;
            while (i < rows.Count)
            {
                // One section at a time.
                string section = rows[i].Section;
                _section = section;
                int sectionStart = Lines.Count;
                if (section != null)
                    Lines.Add(new Line { Kind = Kind.Section, Title = section, FoldKey = SectionKey(section), Depth = 0, Section = section });
                bool sectionFolded = section != null && !Filtering && folded != null && folded.Contains(SectionKey(section));
                int sectionCount = 0;
                int baseDepth = section != null ? 1 : 0;

                var loose = new List<ShapeRow>();
                while (i < rows.Count && rows[i].Section == section)
                {
                    ShapeRow row = rows[i];
                    if (row.CategoryId < 0)
                    {
                        if (Passes(row, search, nonZeroOnly, false)) loose.Add(row);
                        i++;
                        continue;
                    }
                    // Emit the rows before this category first (they are above it in the mesh).
                    sectionCount += EmitLoose(loose, baseDepth, sectionFolded);
                    loose.Clear();

                    var g = new Group { FoldKey = FoldKeyOf(row) };
                    int id = row.CategoryId;
                    if (row.IsMarker) { g.Marker = row; g.Title = row.Category; i++; }
                    else g.Title = row.Category;
                    g.TitleMatches = search != null && !search.IsEmpty && search.Matches(g.Title);
                    while (i < rows.Count && rows[i].Section == section && rows[i].CategoryId == id && !rows[i].IsMarker)
                    {
                        if (Passes(rows[i], search, nonZeroOnly, g.TitleMatches)) g.Rows.Add(rows[i]);
                        i++;
                    }
                    sectionCount += EmitGroup(g, baseDepth, sectionFolded, folded, search, nonZeroOnly);
                }
                sectionCount += EmitLoose(loose, baseDepth, sectionFolded);

                if (section != null)
                {
                    var head = Lines[sectionStart];
                    head.Count = sectionCount;
                    head.Folded = sectionFolded;
                    Lines[sectionStart] = head;
                    if (Filtering && sectionCount == 0) Lines.RemoveAt(sectionStart);
                }
            }
        }

        int EmitLoose(List<ShapeRow> loose, int depth, bool hidden)
        {
            foreach (var row in loose)
            {
                ShownRows.Add(row);
                if (!hidden) Lines.Add(new Line { Kind = Kind.Row, Row = row, Depth = depth, Section = _section });
            }
            return loose.Count;
        }

        int EmitGroup(Group g, int depth, bool hidden, ICollection<string> folded, ShapeSearch search, bool nonZeroOnly)
        {
            bool markerShown = g.Marker != null && g.Marker.MarkerMoves && Passes(g.Marker, search, nonZeroOnly, g.TitleMatches);
            if (Filtering && g.Rows.Count == 0 && !markerShown) return 0;
            bool isFolded = !Filtering && folded != null && folded.Contains(g.FoldKey);
            if (!hidden)
                Lines.Add(new Line
                {
                    Kind = Kind.Heading, Row = g.Marker, Title = g.Title, FoldKey = g.FoldKey, Depth = depth,
                    Count = g.Rows.Count, Folded = isFolded, Section = _section,
                });
            if (markerShown) ShownRows.Add(g.Marker);
            foreach (var row in g.Rows)
            {
                ShownRows.Add(row);
                if (!hidden && !isFolded) Lines.Add(new Line { Kind = Kind.Row, Row = row, Depth = depth + 1, Section = _section });
            }
            return g.Rows.Count;
        }

        bool _sharedOnly;
        string _section;

        bool Passes(ShapeRow row, ShapeSearch search, bool nonZeroOnly, bool categoryMatches)
        {
            if (_sharedOnly && row.OnListedMeshes < 2) return false;
            if (search != null && !search.IsEmpty && !categoryMatches && !search.MatchesNormalized(row.SearchKey)) return false;
            if (nonZeroOnly && row.Value == 0f && !row.IsMixed) return false;
            return true;
        }
    }
}
