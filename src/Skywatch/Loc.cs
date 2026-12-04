using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using KSP.Localization;

namespace Skywatch
{
    /// <summary>
    /// The one door to the game's localizer. Only ObservatoryText, ReportText and this class call it: everything else
    /// asks them for text. Keys are #LOC_Skywatch_* and live in GameData/Skywatch/Localization/*.cfg; a key a language
    /// lacks reads in English (the game's own fallback), and a key English lacks is logged once.
    ///
    /// Plain texts are cached until the language changes, so asking for one every frame costs a dictionary lookup and no
    /// allocation. Templates (with parameters) go through the game's formatter every time: ask for them when the window
    /// refreshes, never every frame.
    /// </summary>
    internal static class Loc
    {
        public const string KeyPrefix = "#LOC_Skywatch_";

        private const string KeyGroupSeparator = "#LOC_Skywatch_Format_GroupSeparator";
        private const string KeyDecimalSeparator = "#LOC_Skywatch_Format_DecimalSeparator";
        private const string KeyListSeparator = "#LOC_Skywatch_Format_ListSeparator";
        private const string KeyListAnd = "#LOC_Skywatch_Format_ListAnd";
        private const string KeyDegrees = "#LOC_Skywatch_Format_Degrees";
        private const string KeyDays = "#LOC_Skywatch_Format_Days";

        private static readonly HashSet<string> Reported = new HashSet<string>();
        private static readonly Dictionary<string, string> Cache = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> Padded = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> Trailed = new Dictionary<string, string>(StringComparer.Ordinal);
        private static string _group;
        private static string _decimal;

        /// <summary>Raised when the player changes the language while the game runs: cached texts must be rebuilt.</summary>
        public static event Action Changed;

        /// <summary>The text of a key that takes no parameters.</summary>
        public static string Text(string key)
        {
            string text;
            if (Cache.TryGetValue(key, out text)) return text;
            Verify(key);
            text = Localizer.Format(key);
            Cache[key] = text;
            return text;
        }

        /// <summary>A template with &lt;&lt;1&gt;&gt;, &lt;&lt;2&gt;&gt;… filled with the parameters, in order.</summary>
        public static string Format(string key, params string[] parameters)
        {
            Verify(key);
            return Localizer.Format(key, parameters);
        }

        /// <summary>
        /// A short text with one space on each side, for joining pieces ("a · b"). The file cannot hold the spaces: a
        /// value is trimmed when it is loaded.
        /// </summary>
        public static string Spaced(string key)
        {
            string text;
            if (Padded.TryGetValue(key, out text)) return text;
            text = " " + Text(key) + " ";
            Padded[key] = text;
            return text;
        }

        /// <summary>A short text followed by one space, for joining pieces ("a; b"): the file cannot hold the space.</summary>
        public static string Trailing(string key)
        {
            string text;
            if (Trailed.TryGetValue(key, out text)) return text;
            text = Text(key) + " ";
            Trailed[key] = text;
            return text;
        }

        /// <summary>The separator of a list of names: the text of the key and one space.</summary>
        public static string ListSeparator() => Trailing(KeyListSeparator);

        /// <summary>Names joined as the language writes a list.</summary>
        public static string Join(IList<string> items) => JoinWith(items, ListSeparator());

        /// <summary>Names written as a sentence does: "A", "A and B", "A, B and C" (the last "and" is the language's).</summary>
        public static string JoinAnd(IList<string> items)
        {
            if (items == null || items.Count == 0) return "";
            if (items.Count == 1) return items[0];
            var head = new List<string>(items);
            head.RemoveAt(head.Count - 1);
            return Format(KeyListAnd, JoinWith(head, ListSeparator()), items[items.Count - 1]);
        }

        public static string JoinWith(IList<string> items, string separator)
        {
            var builder = new StringBuilder();
            for (var i = 0; i < items.Count; i++)
            {
                if (i > 0) builder.Append(separator);
                builder.Append(items[i]);
            }
            return builder.ToString();
        }

        /// <summary>
        /// A number written with the language's separators. The digits come from the invariant culture, so the output does
        /// not depend on the player's system; a minus sign is written as the true minus sign (U+2212).
        /// </summary>
        public static string Number(double value, string format)
        {
            if (_group == null)
            {
                _group = Text(KeyGroupSeparator);
                _decimal = Text(KeyDecimalSeparator);
            }
            var raw = value.ToString(format, CultureInfo.InvariantCulture);
            var builder = new StringBuilder(raw.Length + 2);
            foreach (var c in raw)
            {
                if (c == ',') builder.Append(_group);
                else if (c == '.') builder.Append(_decimal);
                else if (c == '-') builder.Append('−');
                else builder.Append(c);
            }
            return builder.ToString();
        }

        public static string Number(int value) => Number(value, "0");

        public static string Degrees(double value) => Format(KeyDegrees, Number(value, "0"));

        public static string Days(int days) => Format(KeyDays, days.ToString(CultureInfo.InvariantCulture));

        /// <summary>
        /// The game's language event, called by Bootstrap (the game's event lists need an instance method as handler: a
        /// static one makes <c>Add</c> throw).
        /// </summary>
        internal static void OnLanguageSwitched()
        {
            try
            {
                Forget();
                Log.Info("Language switched to " + Localizer.CurrentLanguage);
                var handler = Changed;
                if (handler != null) handler();
            }
            catch (Exception e)
            {
                Log.Exception(e, "Loc.OnLanguageSwitched");
            }
        }

        /// <summary>Drops every cached text; the next ask reads the table again.</summary>
        internal static void Forget()
        {
            Cache.Clear();
            Padded.Clear();
            _group = null;
            _decimal = null;
            Trailed.Clear();
        }

        private static void Verify(string key)
        {
            if (Localizer.Tags.ContainsKey(key) || !Reported.Add(key)) return;
            Log.Warn("Missing localization key " + key);
        }

        /// <summary>Whether the game's table holds the key (the self-test).</summary>
        public static bool Has(string key) => Localizer.Tags.ContainsKey(key);
    }
}
