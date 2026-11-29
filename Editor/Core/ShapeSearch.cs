using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace BaviShapeSliders
{
    /// <summary>
    /// The shape search. A query matches a name when every word of the query is in the name. Case, full-width
    /// characters (ＡＢＣ, ｱｲｳ) and the separators between words (space, _, -, ., ・) do not count, so "eye close"
    /// finds "Eye_Close_L" and "ｗｉｎｋ" finds "wink".
    /// </summary>
    public sealed class ShapeSearch
    {
        readonly string[] _words;

        public ShapeSearch(string query)
        {
            string n = Normalize(query ?? string.Empty);
            var words = new List<string>();
            foreach (string w in n.Split(' '))
                if (w.Length > 0) words.Add(w);
            _words = words.ToArray();
        }

        /// <summary>True when the query has no words: everything matches.</summary>
        public bool IsEmpty => _words.Length == 0;

        public bool Matches(string name) => _words.Length == 0 || MatchesNormalized(Normalize(name ?? string.Empty));

        /// <summary>As <see cref="Matches"/>, for a name already in <see cref="Normalize"/>'s form (kept per row).</summary>
        public bool MatchesNormalized(string normalized)
        {
            if (_words.Length == 0) return true;
            foreach (string w in _words)
                if (normalized.IndexOf(w, System.StringComparison.Ordinal) < 0) return false;
            return true;
        }

        /// <summary>
        /// The form names are compared in: NFKC (full-width to plain), lower case, every run of separators one space,
        /// no space at the ends. Public for tests and for the categories, which group by it.
        /// </summary>
        public static string Normalize(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            string k = text.Normalize(NormalizationForm.FormKC).ToLowerInvariant();
            var sb = new StringBuilder(k.Length);
            bool space = false;
            foreach (char c in k)
            {
                // Invisible characters in real names: a zero-width space ("​Fit"), an emoji's variation selector.
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.Format || (c >= '︀' && c <= '️')) continue;
                if (IsSeparator(c))
                {
                    if (sb.Length > 0) space = true;
                    continue;
                }
                if (space) { sb.Append(' '); space = false; }
                sb.Append(c);
            }
            return sb.ToString();
        }

        static bool IsSeparator(char c)
        {
            if (char.IsWhiteSpace(c)) return true;
            switch (c)
            {
                case '_': case '-': case '.': case '・': case '･': case '/': case '\\': return true;
            }
            return CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.SpaceSeparator;
        }
    }
}
