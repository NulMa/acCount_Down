using AccountDown.Core;
using TMPro;
using UnityEngine;

namespace AccountDown.App
{
    /// <summary>
    /// Drives one authored TMP label from the string table.
    ///
    /// Only for text the scene authors and code never rewrites. Anything a view assigns
    /// at runtime (the balance, the status line, a card face) is localized at the
    /// assignment site instead — putting a key on those would just be overwritten on
    /// the first refresh.
    ///
    /// The label keeps its Korean copy in the scene so the layout is still readable in
    /// the editor without entering Play mode (CLAUDE.md's UI convention); the key only
    /// takes over at runtime.
    /// </summary>
    [RequireComponent(typeof(TMP_Text))]
    [DisallowMultipleComponent]
    public sealed class LocalizedText : MonoBehaviour
    {
        [Tooltip("String-table key, e.g. ui.menu.start. Blank leaves the authored text alone.")]
        [SerializeField] private string key;

        private TMP_Text _target;

        /// <summary>The key this label pulls from — used by the editor tooling and tests.</summary>
        public string Key => key;

        private void Awake() => _target = GetComponent<TMP_Text>();

        // OnEnable rather than Start: panels here are toggled on and off (pause, credits,
        // item offer), and a language switched while one was hidden must still land.
        private void OnEnable() => Refresh();

        /// <summary>Re-read the table. Call after switching language.</summary>
        public void Refresh()
        {
            if (string.IsNullOrEmpty(key)) return;
            if (_target == null) _target = GetComponent<TMP_Text>();
            if (_target != null) _target.text = Loc.T(key);
        }

        /// <summary>Re-resolve every label in the loaded scenes (after a language change).</summary>
        public static void RefreshAll()
        {
            // No sort mode: the overload that takes one is deprecated in 6000.5, and the
            // order does not matter here — every label is refreshed either way.
            foreach (LocalizedText t in FindObjectsByType<LocalizedText>(FindObjectsInactive.Include))
                t.Refresh();
        }
    }
}
