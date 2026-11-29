using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace BaviShapeSliders
{
    /// <summary>
    /// Folding categories for a long shape list, found from the names only.
    ///
    /// Avatar bases put separator shapes between their groups: "===== Eye =====", "────breast_胸────", "&lt;&lt;&lt;Mouth&gt;&gt;&gt;",
    /// "**********EYE**********", "--add--". On the owner's 24 bases every face mesh has them (447 separators in
    /// 15,325 names; the rule below finds every one of them and nothing else). A separator is the same symbol at
    /// both ends of the name (two or more of - _ + ~ . which real names also end with), one symbol repeated, a
    /// letter run of five or more at both ends ("lllll…_Dont_set_keyframes_…lllll"), or a bracket pair. A
    /// separator is a category's heading; the shapes after it, up to the next one, are its category.
    ///
    /// Emptiness is not the test: about a quarter of the separators move vertices and some real shapes are empty.
    /// A separator that moves vertices keeps its own slider on its heading.
    ///
    /// Only the creator's own separators make categories (the owner, 2026-11-29: sort to the creator's intentions, and
    /// where they cannot be told, leave it; more sorting is not better). A list without separators stays as the
    /// creator ordered it, with no headings.
    /// </summary>
    public static class ShapeCategories
    {
        static readonly Regex MarkerPattern = new Regex(
            @"^(?:(?<c>[^\p{L}\p{N}\s_+~.\-])\k<c>*.*\k<c>|(?<w>[_+~.\-])\k<w>+.*\k<w>\k<w>|(?<p>[^\p{L}\p{N}\s])\k<p>+|" +
            @"(?<l>\p{L})\k<l>{4,}.*\k<l>{5}|<.*>|\[.*\]|\(.*\)|【.*】|「.*」|《.*》|〈.*〉)$",
            RegexOptions.CultureInvariant);

        static readonly Regex BlenderSuffix = new Regex(@"\.\d{3}$", RegexOptions.CultureInvariant);
        static readonly Regex LetterEnds = new Regex(@"^(?<l>\p{L})\k<l>{4,}|(?<m>\p{L})\k<m>{4,}$", RegexOptions.CultureInvariant);
        static readonly Regex Underscores = new Regex(@"_{2,}|\s+", RegexOptions.CultureInvariant);

        /// <summary>The name as the rule reads it: NFKC, trimmed, without Blender's ".001".</summary>
        static string Prepare(string name)
        {
            if (string.IsNullOrEmpty(name)) return string.Empty;
            string s = name.Normalize(NormalizationForm.FormKC).Trim();
            return BlenderSuffix.Replace(s, string.Empty);
        }

        public static bool IsMarker(string name)
        {
            string s = Prepare(name);
            return s.Length >= 2 && MarkerPattern.IsMatch(s);
        }

        /// <summary>
        /// What a separator says: "===== Eye =====" is "Eye", "────breast_胸────" is "breast 胸". A separator that
        /// says nothing ("────────────") keeps its own name, so it still reads as a divider.
        /// </summary>
        public static string Title(string name)
        {
            string s = Prepare(name);
            string t = LetterEnds.Replace(s, string.Empty);
            t = TrimDecoration(t);
            t = Underscores.Replace(t, " ").Trim();
            t = TrimDecoration(t);
            return t.Length > 0 ? t : (name ?? string.Empty).Trim();
        }

        static string TrimDecoration(string s)
        {
            int a = 0, z = s.Length - 1;
            while (a <= z && !char.IsLetterOrDigit(s[a])) a++;
            while (z >= a && !char.IsLetterOrDigit(s[z])) z--;
            return a <= z ? s.Substring(a, z - a + 1) : string.Empty;
        }

        /// <summary>
        /// Sets <see cref="ShapeRow.IsMarker"/>, <see cref="ShapeRow.Category"/> and <see cref="ShapeRow.CategoryId"/>
        /// on rows of one section, in order. Category ids are positions (the heading's row index), so two separators
        /// with one title stay two categories. Rows before the first separator, and every row of a list with none,
        /// are under no category.
        /// </summary>
        public static void Assign(IList<ShapeRow> rows, bool separators = true, bool vrc = true)
        {
            string title = null; int id = -1;
            for (int i = 0; i < rows.Count; i++)
            {
                rows[i].IsMarker = separators && IsMarker(rows[i].Name);
                if (rows[i].IsMarker)
                {
                    title = Title(rows[i].Name);
                    id = i;
                }
                rows[i].Category = title;
                rows[i].CategoryId = id;
            }
            if (vrc) AssignVrc(rows);
        }

        /// <summary>The VRC category's title.</summary>
        public const string VrcTitle = "VRC";

        /// <summary>A VRChat shape: its name starts with "vrc." (visemes vrc.v_aa…, vrc.blink, vrc.lowerlid…, Looking Up/Down).</summary>
        public static bool IsVrcShape(string name) =>
            name != null && name.TrimStart().StartsWith("vrc.", System.StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// VRChat's shapes are named by VRChat's own rule ("vrc."), so they can be told without guessing: a run of them
        /// that no separator of the creator's already holds becomes a VRC category, in place. On the owner's bases 19 of
        /// 24 faces open with 15 to 23 of them before their first separator.
        /// </summary>
        static void AssignVrc(IList<ShapeRow> rows)
        {
            int i = 0;
            while (i < rows.Count)
            {
                if (rows[i].CategoryId >= 0 || rows[i].IsMarker || !IsVrcShape(rows[i].Name)) { i++; continue; }
                int start = i;
                while (i < rows.Count && rows[i].CategoryId < 0 && !rows[i].IsMarker && IsVrcShape(rows[i].Name)) i++;
                if (i - start < 2) continue;   // a lone vrc. shape needs no heading
                for (int k = start; k < i; k++)
                {
                    rows[k].Category = VrcTitle;
                    rows[k].CategoryId = start;
                }
            }
        }
    }
}
