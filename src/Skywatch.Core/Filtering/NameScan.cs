using System;
using System.Collections.Generic;

namespace Skywatch.Core.Filtering
{
    /// <summary>
    /// Finds body names in plain text: whole words, case-sensitive. Longer names claim their characters first, and a
    /// known name wins over a hidden one of the same length, so a hidden "Gael" is not found inside a known
    /// "Gael Prime", while a hidden "Gael II" is still found next to a known "Gael".
    /// </summary>
    public static class NameScan
    {
        private struct Name
        {
            public string Text;
            public bool Hidden;
        }

        /// <summary>The hidden names that appear in any of the texts.</summary>
        public static ICollection<string> Find(IEnumerable<string> texts, IEnumerable<string> hiddenNames,
            IEnumerable<string> knownNames)
        {
            var found = new HashSet<string>(StringComparer.Ordinal);
            var names = new List<Name>();
            Add(names, hiddenNames, true);
            if (names.Count == 0 || texts == null) return found;
            Add(names, knownNames, false);
            names.Sort(Compare);

            foreach (var text in texts)
            {
                if (string.IsNullOrEmpty(text)) continue;
                var claimed = new bool[text.Length];
                foreach (var name in names)
                {
                    for (var at = text.IndexOf(name.Text, StringComparison.Ordinal); at >= 0;
                         at = text.IndexOf(name.Text, at + 1, StringComparison.Ordinal))
                    {
                        if (!IsWholeWord(text, at, name.Text.Length) || Overlaps(claimed, at, name.Text.Length)) continue;
                        for (var i = at; i < at + name.Text.Length; i++) claimed[i] = true;
                        if (name.Hidden) found.Add(name.Text);
                    }
                }
            }
            return found;
        }

        private static void Add(List<Name> names, IEnumerable<string> source, bool hidden)
        {
            if (source == null) return;
            foreach (var text in source)
            {
                if (!string.IsNullOrEmpty(text)) names.Add(new Name { Text = text, Hidden = hidden });
            }
        }

        private static int Compare(Name a, Name b)
        {
            if (a.Text.Length != b.Text.Length) return b.Text.Length.CompareTo(a.Text.Length);
            if (a.Hidden != b.Hidden) return a.Hidden ? 1 : -1;
            return string.CompareOrdinal(a.Text, b.Text);
        }

        private static bool IsWholeWord(string text, int at, int length) =>
            (at == 0 || !char.IsLetterOrDigit(text[at - 1])) &&
            (at + length == text.Length || !char.IsLetterOrDigit(text[at + length]));

        private static bool Overlaps(bool[] claimed, int at, int length)
        {
            for (var i = at; i < at + length; i++)
            {
                if (claimed[i]) return true;
            }
            return false;
        }
    }
}
