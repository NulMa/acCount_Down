using AccountDown.Core;
using UnityEngine;

namespace AccountDown.App
{
    /// <summary>
    /// Persists the in-progress run so closing the game does not cost it. A run is
    /// fifteen accounts long; before this, quitting mid-run threw all of it away.
    ///
    /// PlayerPrefs rather than a file under persistentDataPath: the payload is a few
    /// hundred bytes, and PlayerPrefs is the one store that behaves the same on the
    /// Windows build and in WebGL (where it is backed by IndexedDB and needs no manual
    /// filesystem sync). SoundSettings already stores its state the same way.
    ///
    /// The run itself is not stored — only its seed, position and build. Accounts are
    /// regenerated from the seed, which is exact because generation stopped depending
    /// on the wall clock (T-02).
    /// </summary>
    public static class RunSaveStore
    {
        private const string Key = "accountdown.run.v1";

        /// <summary>True if a resumable run is stored and survives validation.</summary>
        public static bool HasSave => Load() != null;

        /// <summary>Write the run over any previous save.</summary>
        public static void Save(RunManager run)
        {
            if (run == null) { Clear(); return; }

            // A finished run is not something to resume into.
            if (run.RunComplete) { Clear(); return; }

            string json = JsonUtility.ToJson(run.Capture());
            PlayerPrefs.SetString(Key, json);
            PlayerPrefs.Save();
        }

        /// <summary>
        /// The stored run, or null when there is none, it is unreadable, or it fails
        /// validation. Every failure path is the same: no save. A corrupt blob must
        /// send the player to a fresh run, never into a half-restored one.
        /// </summary>
        public static RunManager Load()
        {
            if (!PlayerPrefs.HasKey(Key)) return null;

            string json = PlayerPrefs.GetString(Key, null);
            if (string.IsNullOrEmpty(json)) return null;

            RunSnapshot snap;
            try
            {
                snap = JsonUtility.FromJson<RunSnapshot>(json);
            }
            catch (System.Exception e)
            {
                // Malformed JSON is not an exceptional condition here — a partially
                // written save is exactly what a mid-write crash leaves behind.
                Debug.LogWarning($"[RunSaveStore] discarding unreadable save: {e.Message}");
                Clear();
                return null;
            }

            RunManager run = RunManager.FromSnapshot(snap);
            if (run == null)
            {
                Debug.LogWarning("[RunSaveStore] discarding save that failed validation.");
                Clear();
            }
            return run;
        }

        /// <summary>Drop the stored run (run finished, abandoned, or unreadable).</summary>
        public static void Clear()
        {
            if (!PlayerPrefs.HasKey(Key)) return;
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.Save();
        }
    }
}
