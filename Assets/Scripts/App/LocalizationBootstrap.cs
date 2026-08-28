using AccountDown.Core;
using UnityEngine;

namespace AccountDown.App
{
    /// <summary>
    /// Loads the string table before anything draws.
    ///
    /// Runs off [RuntimeInitializeOnLoadMethod] rather than a scene object on purpose:
    /// both scenes need the table, and an object one of them forgot to carry would show
    /// up as a screen full of "#ui.something" markers. This way there is nothing to wire
    /// and nothing to forget.
    /// </summary>
    public static class LocalizationBootstrap
    {
        /// <summary>Player-chosen language code; falls back to <see cref="DefaultLanguage"/>.</summary>
        public const string LanguageKey = "acd.language";

        public const string DefaultLanguage = "ko";

        /// <summary>Resources path holding one "&lt;code&gt;.txt" table per language.</summary>
        private const string Folder = "Localization/";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void Init() => Apply(PlayerPrefs.GetString(LanguageKey, DefaultLanguage));

        /// <summary>
        /// Switch language and remember the choice. Falls back to the default table if
        /// the requested one is missing, so a stale preference cannot leave the game
        /// with no text at all.
        /// </summary>
        public static void Apply(string language)
        {
            if (!LoadInto(language) && language != DefaultLanguage)
            {
                Debug.LogWarning($"[Localization] no table for '{language}', falling back to '{DefaultLanguage}'.");
                LoadInto(DefaultLanguage);
            }

            // No-op on the BeforeSceneLoad pass (nothing is loaded yet); it matters when
            // the language changes while the player is looking at a menu.
            LocalizedText.RefreshAll();
        }

        /// <summary>Set the language for this and future sessions.</summary>
        public static void SetLanguage(string language)
        {
            PlayerPrefs.SetString(LanguageKey, language);
            PlayerPrefs.Save();
            Apply(language);
        }

        private static bool LoadInto(string language)
        {
            if (string.IsNullOrEmpty(language)) return false;

            var asset = Resources.Load<TextAsset>(Folder + language);
            if (asset == null) return false;

            var table = Loc.Parse(asset.text);
            if (table.Count == 0)
            {
                Debug.LogWarning($"[Localization] '{language}' table parsed to zero entries.");
                return false;
            }

            Loc.Load(language, table);
            return true;
        }
    }
}
