using AccountDown.Core;
using UnityEngine;

namespace AccountDown.App
{
    /// <summary>
    /// What the player has earned across runs, as opposed to inside one.
    ///
    /// Only two things live here: the highest ascension they may select, and the highest
    /// they have actually cleared. That is the whole meta layer, and deliberately so —
    /// a ladder you climb one rung at a time is the thing that makes a second run mean
    /// something, and anything more would be inventing systems the game has not earned.
    ///
    /// PlayerPrefs for the same reason the run save uses it: it behaves identically in
    /// the Windows build and in WebGL, where it is backed by IndexedDB.
    /// </summary>
    public static class MetaProgress
    {
        private const string UnlockedKey = "acd.ascension.unlocked";
        private const string ClearedKey = "acd.ascension.cleared";

        /// <summary>
        /// Highest level the player may start a run at. Level 0 is always available.
        /// Clamped on read so a hand-edited preference cannot open the whole ladder.
        /// </summary>
        public static int HighestUnlocked
            => Ascension.Clamp(PlayerPrefs.GetInt(UnlockedKey, Ascension.None));

        /// <summary>Highest level actually finished, or -1 if none. Purely a record.</summary>
        public static int HighestCleared
        {
            get
            {
                int v = PlayerPrefs.GetInt(ClearedKey, -1);
                return v < 0 ? -1 : Ascension.Clamp(v);
            }
        }

        /// <summary>
        /// Note that a run was cleared at <paramref name="level"/>, which opens the next
        /// rung. Clearing a level already beaten does not close anything.
        /// </summary>
        public static void RecordCleared(int level)
        {
            level = Ascension.Clamp(level);

            if (level > HighestCleared)
                PlayerPrefs.SetInt(ClearedKey, level);

            int next = Ascension.Clamp(level + 1);
            if (next > HighestUnlocked)
                PlayerPrefs.SetInt(UnlockedKey, next);

            PlayerPrefs.Save();
        }

        /// <summary>Wipe the ladder. For a settings "reset progress" and for testing.</summary>
        public static void Reset()
        {
            PlayerPrefs.DeleteKey(UnlockedKey);
            PlayerPrefs.DeleteKey(ClearedKey);
            PlayerPrefs.Save();
        }
    }
}
