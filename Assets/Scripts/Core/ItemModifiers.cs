using System.Collections.Generic;

namespace AccountDown.Core
{
    /// <summary>
    /// Aggregated, deterministic rule changes from the equipped items. The default
    /// (no items) is identity: win band [0,0], no deltas, ×1 interest.
    /// <see cref="GameSession"/> consults this; because it is deterministic,
    /// <see cref="AccountSolver"/> can verify any loadout.
    /// </summary>
    public sealed class ItemModifiers
    {
        public int WinLow;                 // win band low bound (<= 0)
        public int WinHigh;                // win band high bound (>= 0)
        public int HandSizeDelta;
        public int TurnsDelta;
        public double InterestRateMul = 1.0;
        public int LastTurnAutoDeduct;

        /// <summary>
        /// Change to the discards allowed per account. Negative takes them away.
        ///
        /// Solver-exempt by construction: AccountSolver only ever plays cards, never
        /// discards, so its winning line does not depend on this. That makes it a
        /// difficulty lever that cannot render an account unclearable — unlike turns or
        /// starting balance, which the generator has to absorb.
        /// </summary>
        public int DiscardDelta;

        /// <summary>
        /// Extra cards mixed into the deck, with values rolled rather than authored.
        ///
        /// Consumed by <see cref="AccountGenerator"/> only, and consumed *before* the
        /// solver check — by the time a <see cref="GameSession"/> exists these are already
        /// part of <c>AccountConfig.DeckValues</c>, so nothing downstream should add them
        /// again. That ordering is the whole safety argument: the account is verified
        /// against the deck the player actually gets, rolled card and all.
        /// </summary>
        public int DeckExtraCards;

        /// <summary>
        /// Opening turns that charge no interest.
        ///
        /// Only ever makes an account easier, so the generator absorbs it without a
        /// fight — but it is still deterministic and still reaches the solver, so the
        /// account is verified with the grace period rather than in spite of it.
        /// </summary>
        public int SkipInterestTurns;

        /// <summary>
        /// The win band as it is actually applied: <c>[BandLow, BandHigh]</c>, always
        /// containing exact zero.
        ///
        /// Events are allowed to *narrow* the band (Wire Transfer, Safe Deposit Fee),
        /// which they express as a positive <see cref="WinLow"/> or a negative
        /// <see cref="WinHigh"/>. Composed against a build that never widened it, that
        /// would invert the band — high below low — and then no balance at all satisfies
        /// the landing check. The account is unwinnable, the generator rejects every
        /// candidate, and its fallback ships one anyway. The whole fairness gate goes
        /// quiet.
        ///
        /// Clamping here rather than while composing keeps it order-independent: a build
        /// of +2 then −3 and one of −3 then +2 must mean the same thing.
        /// </summary>
        public int BandLow => WinLow < 0 ? WinLow : 0;

        /// <inheritdoc cref="BandLow"/>
        public int BandHigh => WinHigh > 0 ? WinHigh : 0;

        public void Apply(ItemDefinition item)
        {
            if (item == null) return;
            WinLow += item.WinLow;
            WinHigh += item.WinHigh;
            HandSizeDelta += item.HandSizeDelta;
            TurnsDelta += item.TurnsDelta;
            // Additive, not multiplicative: each core adds its delta from ×1, so
            // stacking two "+50%" cores gives ×2.0, not ×2.25 — interest can't snowball
            // into a runaway the moment you take two interest cores.
            InterestRateMul += item.InterestRateMul - 1.0;
            LastTurnAutoDeduct += item.LastTurnAutoDeduct;
            DeckExtraCards += item.DeckExtraCards;
            SkipInterestTurns += item.SkipInterestTurns;
        }

        /// <summary>An independent copy of this set.</summary>
        public ItemModifiers Copy() => new ItemModifiers
        {
            WinLow = WinLow,
            WinHigh = WinHigh,
            HandSizeDelta = HandSizeDelta,
            TurnsDelta = TurnsDelta,
            InterestRateMul = InterestRateMul,
            LastTurnAutoDeduct = LastTurnAutoDeduct,
            DiscardDelta = DiscardDelta,
            DeckExtraCards = DeckExtraCards,
            SkipInterestTurns = SkipInterestTurns,
        };

        public static ItemModifiers From(IEnumerable<ItemDefinition> items)
        {
            var m = new ItemModifiers();
            if (items != null)
                foreach (ItemDefinition it in items)
                    m.Apply(it);
            return m;
        }

        /// <summary>
        /// Compose with another set (e.g. loadout + one-shot event mods). Always a new
        /// object, never <c>this</c>.
        ///
        /// Returning <c>this</c> for a null argument would hand the caller the run's own
        /// loadout instead of a per-account copy. Nothing writes through it today, but
        /// the fields are public and mutable, so the first place that does would silently
        /// bake a one-shot event effect into the build for the rest of the run.
        /// </summary>
        public ItemModifiers Plus(ItemModifiers other)
        {
            if (other == null) return Copy();
            return new ItemModifiers
            {
                WinLow = WinLow + other.WinLow,
                WinHigh = WinHigh + other.WinHigh,
                HandSizeDelta = HandSizeDelta + other.HandSizeDelta,
                TurnsDelta = TurnsDelta + other.TurnsDelta,
                InterestRateMul = InterestRateMul + other.InterestRateMul - 1.0,  // additive (subtract one base ×1)
                LastTurnAutoDeduct = LastTurnAutoDeduct + other.LastTurnAutoDeduct,
                DiscardDelta = DiscardDelta + other.DiscardDelta,
                DeckExtraCards = DeckExtraCards + other.DeckExtraCards,
                SkipInterestTurns = SkipInterestTurns + other.SkipInterestTurns,
            };
        }
    }
}
