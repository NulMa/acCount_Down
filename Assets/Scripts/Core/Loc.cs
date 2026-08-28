using System.Collections.Generic;

namespace AccountDown.Core
{
    /// <summary>
    /// The game's string table. Deliberately tiny: the whole game is a few hundred
    /// strings, and com.unity.localization is a dependency the jam rules do not allow
    /// us to add on a whim (CLAUDE.md). Core owns the lookup but never the loading —
    /// it stays UnityEngine-free, so the App layer reads the table off disk and hands
    /// it in through <see cref="Load"/>.
    ///
    /// Core types hold ids and numbers, never display text. An item knows it is
    /// "overdraft"; what that reads as on screen is this table's problem. That is what
    /// lets a translator work without touching the game-logic assembly — which was the
    /// real cost of the old arrangement, where Korean copy sat in static fields inside
    /// ItemDefinition and EventDefinition.
    /// </summary>
    public static class Loc
    {
        private static Dictionary<string, string> _table = new Dictionary<string, string>();

        /// <summary>Language code of the loaded table ("ko", "en", ...). Empty until loaded.</summary>
        public static string Language { get; private set; } = string.Empty;

        /// <summary>Every key in the loaded table — for tooling and coverage tests.</summary>
        public static IEnumerable<string> Keys => _table.Keys;

        public static int Count => _table.Count;

        /// <summary>
        /// Install a table. Replaces any previous one wholesale, so switching language
        /// is just another Load.
        /// </summary>
        public static void Load(string language, IDictionary<string, string> entries)
        {
            Language = language ?? string.Empty;
            _table = entries != null
                ? new Dictionary<string, string>(entries)
                : new Dictionary<string, string>();
        }

        /// <summary>Forget the table (tests, and switching back to an unloaded state).</summary>
        public static void Clear()
        {
            Language = string.Empty;
            _table = new Dictionary<string, string>();
        }

        public static bool Has(string key) => key != null && _table.ContainsKey(key);

        /// <summary>
        /// Parse a table file: one "key&lt;TAB&gt;value" per line, '#' comments and blank
        /// lines ignored. Tab-separated rather than CSV because the copy is full of
        /// commas and quotes and none of it contains tabs — so the parser stays a split
        /// instead of growing quoting rules.
        ///
        /// A literal "\n" in a value becomes a real newline, which is the one escape the
        /// UI actually needs. Later duplicates of a key win, so a language file can
        /// append an override without editing the line above.
        /// </summary>
        public static Dictionary<string, string> Parse(string text)
        {
            var table = new Dictionary<string, string>();
            if (string.IsNullOrEmpty(text)) return table;

            foreach (string raw in text.Split('\n'))
            {
                string line = raw.TrimEnd('\r', '\n');
                if (line.Length == 0) continue;

                string trimmed = line.TrimStart();
                if (trimmed.Length == 0 || trimmed[0] == '#') continue;

                int tab = line.IndexOf('\t');
                if (tab <= 0) continue;   // no key, or no separator — skip rather than guess

                string key = line.Substring(0, tab).Trim();
                string value = line.Substring(tab + 1).Trim().Replace("\\n", "\n");
                if (key.Length == 0) continue;

                table[key] = value;
            }
            return table;
        }

        /// <summary>
        /// The string for <paramref name="key"/>, or "#key" when it is missing.
        ///
        /// Missing text renders as a visible marker rather than an empty string or an
        /// exception: a blank label looks like a layout bug and gets ignored, whereas
        /// "#item.overdraft.name" on screen is unmistakably a missing translation.
        /// </summary>
        public static string T(string key)
        {
            if (string.IsNullOrEmpty(key)) return string.Empty;
            return _table.TryGetValue(key, out string value) ? value : "#" + key;
        }

        /// <summary>
        /// As <see cref="T(string)"/>, with positional {0}/{1} substitution.
        ///
        /// Formatting lives in the table, not in code that concatenates fragments: word
        /// order differs between languages, so "패 {0}" has to be one translatable unit
        /// rather than a label glued to a number at the call site.
        /// </summary>
        public static string T(string key, params object[] args)
        {
            string form = T(key);
            if (args == null || args.Length == 0) return form;
            try
            {
                return string.Format(form, args);
            }
            catch (System.FormatException)
            {
                // A translator typing a stray brace should not crash the board.
                return form;
            }
        }
    }
}
