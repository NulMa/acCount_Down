namespace AccountDown.Core
{
    /// <summary>What playing a card would lead to, without committing to it.</summary>
    public enum PlayOutcome
    {
        /// <summary>The account continues; interest has been applied.</summary>
        Continue,

        /// <summary>Lands inside the win band — this card clears the account.</summary>
        Win,

        /// <summary>Drops below the win band — this card loses the account.</summary>
        Overshoot,

        /// <summary>Survives the landing check but burns the last turn.</summary>
        OutOfTurns
    }

    /// <summary>
    /// A read-only look at the result of a candidate play. The board shows this on
    /// hover so the player reads the consequence instead of doing the arithmetic —
    /// the game claims to be perfect-information, so the numbers should be visible.
    /// </summary>
    public readonly struct PlayPreview
    {
        /// <summary>Where the play lands the account.</summary>
        public readonly PlayOutcome Outcome;

        /// <summary>
        /// Balance the player would face next turn, interest included. For
        /// <see cref="PlayOutcome.Win"/> and <see cref="PlayOutcome.Overshoot"/>
        /// this is the landing balance, because the account ends before interest runs.
        /// </summary>
        public readonly int Balance;

        /// <summary>Interest that would be added, or 0 when the account ends first.</summary>
        public readonly int Interest;

        public PlayPreview(PlayOutcome outcome, int balance, int interest)
        {
            Outcome = outcome;
            Balance = balance;
            Interest = interest;
        }
    }
}
