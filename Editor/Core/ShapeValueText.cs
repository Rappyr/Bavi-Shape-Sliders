using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace BaviShapeSliders
{
    /// <summary>
    /// Shape values as text, for Copy and Paste through the system clipboard: one shape a line, its name, a tab,
    /// its value. A first line names the format, a second where the values came from; both start with '#'; a line
    /// that starts with '#' and has no tab is skipped when reading. Values are written with a dot and every digit they
    /// need, so a value reads back as exactly the same number on any machine.
    ///
    /// Reading is lenient, because people paste lists they typed: "name = value" and "name: value" are read too,
    /// a decimal comma is read when the line has no dot, and a line that is not a shape value is counted, not an
    /// error. Format number 1; a later number is read only if its lines still parse (never guessed at).
    /// </summary>
    public static class ShapeValueText
    {
        public const int Format = 1;
        public const string Magic = "# Bavi ShapeList+: shape values, format ";
        /// <summary>The first line up to 1.1.0, the tool's name before: still read.</summary>
        internal const string OldMagic = "# Bavi Shape Sliders: shape values, format ";

        public struct Entry
        {
            public string Name;
            public float Value;
            public Entry(string name, float value) { Name = name; Value = value; }
        }

        public sealed class ReadResult
        {
            public readonly List<Entry> Entries = new List<Entry>();
            /// <summary>Lines that were not empty, not a comment and not a shape value.</summary>
            public int SkippedLines;
            /// <summary>The format number of the first line, or 0 when the text did not start with it.</summary>
            public int FormatNumber;
            /// <summary>The second line's "from" text, or empty.</summary>
            public string Source = string.Empty;
            /// <summary>A name that came twice: the later value wins, and the name is listed here once.</summary>
            public readonly List<string> Duplicates = new List<string>();
        }

        public static string Write(IEnumerable<Entry> entries, string source)
        {
            var sb = new StringBuilder();
            sb.Append(Magic).Append(Format.ToString(CultureInfo.InvariantCulture)).Append('\n');
            if (!string.IsNullOrEmpty(source)) sb.Append("# From: ").Append(source.Replace('\n', ' ')).Append('\n');
            foreach (var e in entries)
                sb.Append(e.Name).Append('\t').Append(e.Value.ToString("R", CultureInfo.InvariantCulture)).Append('\n');
            return sb.ToString();
        }

        public static ReadResult Read(string text)
        {
            var result = new ReadResult();
            if (string.IsNullOrEmpty(text)) return result;
            var seen = new Dictionary<string, int>();
            string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (line.Trim().Length == 0) continue;
                string trimmed = line.TrimStart();
                // A comment starts with '#' and has no tab: a shape whose name starts with '#' is still read.
                if (trimmed.StartsWith("#") && line.IndexOf('\t') < 0)
                {
                    string magic = trimmed.StartsWith(OldMagic) ? OldMagic : Magic;
                    if (trimmed.StartsWith(magic) &&
                        int.TryParse(trimmed.Substring(magic.Length).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int f))
                        result.FormatNumber = f;
                    else if (trimmed.StartsWith("# From:"))
                        result.Source = trimmed.Substring("# From:".Length).Trim();
                    continue;
                }
                if (!TryParseLine(line, out string name, out float value)) { result.SkippedLines++; continue; }
                if (seen.TryGetValue(name, out int at))
                {
                    result.Entries[at] = new Entry(name, value);
                    if (!result.Duplicates.Contains(name)) result.Duplicates.Add(name);
                }
                else
                {
                    seen[name] = result.Entries.Count;
                    result.Entries.Add(new Entry(name, value));
                }
            }
            return result;
        }

        /// <summary>One line: "name\tvalue" first; else the last '=' or ':' splits it. The name keeps inner spaces.</summary>
        internal static bool TryParseLine(string line, out string name, out float value)
        {
            name = null; value = 0f;
            int cut = line.LastIndexOf('\t');
            if (cut < 0) cut = line.LastIndexOf('=');
            if (cut < 0) cut = line.LastIndexOf(':');
            if (cut <= 0) return false;
            // A tab-separated line keeps its name exactly (names may start or end with spaces); others are trimmed.
            name = line[cut] == '\t' ? line.Substring(0, cut) : line.Substring(0, cut).Trim();
            if (name.Length == 0) return false;
            string number = line.Substring(cut + 1).Trim();
            return TryParseNumber(number, out value);
        }

        internal static bool TryParseNumber(string text, out float value)
        {
            value = 0f;
            if (string.IsNullOrEmpty(text)) return false;
            if (text.IndexOf('.') < 0 && text.IndexOf(',') >= 0) text = text.Replace(',', '.');
            if (!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value)) return false;
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
