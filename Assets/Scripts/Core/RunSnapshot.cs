using System;

namespace AccountDown.Core
{
    /// <summary>
    /// A run reduced to the values needed to rebuild it. Plain fields on purpose:
    /// the App layer hands this straight to Unity's JsonUtility, which only sees
    /// public fields on a [Serializable] type.
    ///
    /// A run is a pure function of its master seed (see <see cref="AccountGenerator"/>,
    /// which stopped depending on the wall clock in T-02), so the accounts themselves
    /// are never stored — only the seed, how far the player got, and the build. That
    /// keeps a save a few hundred bytes and means a save can never disagree with the
    /// generator about what account 7 looks like.
    ///
    /// Granularity is one account. Resuming replays the current account from its start
    /// rather than mid-turn, which is the clean seam: everything below is run state,
    /// with no board or presentation state entangled in it.
    /// </summary>
    [Serializable]
    public sealed class RunSnapshot
    {
        /// <summary>Bumped when the shape below changes so stale saves are discarded, not misread.</summary>
        public const int CurrentVersion = 1;

        public int Version = CurrentVersion;

        public int MasterSeed;
        public int AccountIndex;
        public int AuditsPerRun;
        public int AccountsPerAudit;

        /// <summary>Equipped cores, by <see cref="ItemDefinition.Id"/>.</summary>
        public string[] ItemIds = Array.Empty<string>();

        /// <summary>
        /// Held stamps, by <see cref="StampDefinition.Id"/>. Which of them have been
        /// pressed is deliberately not stored: stamps recharge every account and a save
        /// is taken at an account boundary, so they are always full at restore.
        ///
        /// No version bump when this field appeared — a save written before stamps
        /// existed restores with none held, which is exactly what that run had. The
        /// version is for shapes that cannot be read safely, not for every addition.
        /// </summary>
        public string[] StampIds = Array.Empty<string>();

        /// <summary>
        /// Difficulty tier the run is being played at. Part of the loadout the generator
        /// sees, so a resume that forgot it would rebuild the rest of the run easier than
        /// the one the player took on.
        /// </summary>
        public int AscensionLevel;

        /// <summary>Events already shown, so a resumed run keeps drawing without repeats.</summary>
        public string[] SeenEventIds = Array.Empty<string>();

        /// <summary>
        /// Run-long interest weight from an event (Guarantor). Part of the loadout the
        /// generator sees, so losing it on resume would rebuild every remaining account
        /// differently — and easier than the run the player agreed to.
        /// </summary>
        public double PersistentInterestMul = 1.0;

        // ---- One-shot event effects queued for a specific upcoming account ----
        // -1 means nothing is queued.
        public int PendingForIndex = -1;
        public double PendingBalanceMul = 1.0;
        public int PendingBalanceDelta;

        /// <summary>True when the six fields below carry a queued modifier set.</summary>
        public bool HasPendingMods;
        public int PendingWinLow;
        public int PendingWinHigh;
        public int PendingHandSizeDelta;
        public int PendingTurnsDelta;
        public double PendingInterestRateMul = 1.0;
        public int PendingLastTurnAutoDeduct;

        /// <summary>
        /// Cheap sanity check before a snapshot is trusted. A save that fails this is
        /// treated as absent — a corrupted file should drop the player back to a new
        /// run, never into a malformed one.
        /// </summary>
        public bool IsValid()
        {
            if (Version != CurrentVersion) return false;
            if (AuditsPerRun < 1 || AccountsPerAudit < 1) return false;
            if (AccountIndex < 0 || AccountIndex > AuditsPerRun * AccountsPerAudit) return false;
            if (PendingInterestRateMul <= 0.0) return false;
            // A zero-filled blob would otherwise restore a run whose interest is
            // permanently multiplied by nothing.
            if (PersistentInterestMul <= 0.0) return false;
            if (AscensionLevel < Ascension.None || AscensionLevel > Ascension.MaxLevel) return false;
            return true;
        }
    }
}
