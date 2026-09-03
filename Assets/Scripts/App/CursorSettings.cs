using System;
using UnityEngine;

namespace AccountDown.App
{
    /// <summary>
    /// Whether the frog's hand stands in for the pointer.
    ///
    /// It is on by default because the hand is the game's voice — the fiction is that
    /// you are the one at the desk. But it is a costume over the OS cursor, and a
    /// costume does not fit everyone: a player running an enlarged or high-contrast
    /// cursor for accessibility loses it entirely, and on a high-DPI or multi-monitor
    /// setup a software pointer can lag or land off by a hair. Turning it off gives the
    /// real cursor back.
    /// </summary>
    public static class CursorSettings
    {
        public const string HandCursorKey = "acd.cursor.hand";

        /// <summary>Raised when the choice changes, so a live <see cref="PointerHand"/> re-reads.</summary>
        public static event Action Changed;

        public static bool UseHandCursor
        {
            get => PlayerPrefs.GetInt(HandCursorKey, 1) != 0;
            set
            {
                PlayerPrefs.SetInt(HandCursorKey, value ? 1 : 0);
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }
    }
}
