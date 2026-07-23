namespace AccountDown.Core
{
    /// <summary>
    /// Terminal-or-playing state of a single account (stage).
    /// </summary>
    public enum GameStatus
    {
        /// <summary>Account is in progress; the player may still act.</summary>
        Playing,

        /// <summary>Balance landed exactly on 0 — victory.</summary>
        Won,

        /// <summary>Balance dropped below 0 (overshoot) — defeat.</summary>
        LostOvershoot,

        /// <summary>Turns ran out with a non-zero balance — defeat.</summary>
        LostTurns
    }
}
