using System;
using System.Collections.Generic;

namespace AccountDown.Core
{
    /// <summary>
    /// The tunable definition of a single account (stage): the whole puzzle is
    /// expressed as numbers, so level design == editing this data.
    /// Pure data — no UnityEngine dependency (a ScriptableObject in the Data
    /// layer can build one of these).
    /// </summary>
    public sealed class AccountConfig
    {
        /// <summary>Starting balance to burn down to exactly 0.</summary>
        public int InitialBalance { get; }

        /// <summary>End-of-turn interest rate applied to the balance (e.g. 0.1 = 10%). Ceil-rounded.</summary>
        public double InterestRate { get; }

        /// <summary>Number of turns available before the countdown hits zero.</summary>
        public int Turns { get; }

        /// <summary>How many cards the player holds at once.</summary>
        public int HandSize { get; }

        /// <summary>Face values that make up the draw pile (a multiset of spend amounts).</summary>
        public IReadOnlyList<int> DeckValues { get; }

        /// <summary>
        /// If true, the deck is shuffled (roguelite variety). If false, cards are
        /// drawn in the listed order — a deterministic, hand-authored puzzle whose
        /// solvability can be verified (see <see cref="AccountSolver"/>).
        /// </summary>
        public bool ShuffleDeck { get; }

        public AccountConfig(int initialBalance, double interestRate, int turns, int handSize, IReadOnlyList<int> deckValues, bool shuffleDeck = true)
        {
            if (initialBalance <= 0) throw new ArgumentOutOfRangeException(nameof(initialBalance));
            if (interestRate < 0) throw new ArgumentOutOfRangeException(nameof(interestRate));
            if (turns <= 0) throw new ArgumentOutOfRangeException(nameof(turns));
            if (handSize <= 0) throw new ArgumentOutOfRangeException(nameof(handSize));
            if (deckValues == null || deckValues.Count == 0) throw new ArgumentException("Deck must contain at least one card.", nameof(deckValues));

            InitialBalance = initialBalance;
            InterestRate = interestRate;
            Turns = turns;
            HandSize = handSize;
            DeckValues = deckValues;
            ShuffleDeck = shuffleDeck;
        }
    }
}
