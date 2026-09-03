namespace AccountDown.Core
{
    /// <summary>
    /// A run-long "core" item: a deterministic bundle of rule changes (double-edged
    /// per 기획 §5). Deterministic so an equipped loadout stays solver-verifiable.
    /// Banking-themed names/flavor come from Docs/아이템_아이디어.md.
    /// </summary>
    public sealed class ItemDefinition
    {
        public string Id;

        /// <summary>Display name, resolved from the string table by <see cref="Id"/>.</summary>
        public string Name => Loc.T("item." + Id + ".name");

        /// <summary>Flavor line, resolved from the string table by <see cref="Id"/>.</summary>
        public string Flavor => Loc.T("item." + Id + ".flavor");

        // Win band widens from the default exact-0 to [WinLow, WinHigh].
        public int WinLow;       // <= 0 (allow undershoot / negative landing)
        public int WinHigh;      // >= 0 (allow overshoot landing)

        public int HandSizeDelta;
        public int TurnsDelta;
        public double InterestRateMul = 1.0;
        public int LastTurnAutoDeduct;   // forced subtraction on the final turn

        /// <summary>
        /// This is not a core you keep — it is a pick that resolves into one.
        ///
        /// Taking it rolls a real core from the pool immediately, and that core is what
        /// gets equipped; the envelope itself never enters the build. Which is what makes
        /// it safe: the roll lands at an account boundary, before the next account is
        /// generated, so the generator verifies against the resolved loadout like any
        /// other. See Docs/무작위_효과_검증.md §4 — the most random-looking item in the
        /// set is the one that needs no new engine surface at all.
        /// </summary>
        public bool ResolvesToRandomItem;
    }

    /// <summary>The jam MVP item set (deterministic, solver-verifiable).</summary>
    public static class ItemLibrary
    {
        public static readonly ItemDefinition LaundryMachine = new ItemDefinition
        {
            Id = "laundry_machine",
            WinLow = -2, WinHigh = 2, HandSizeDelta = -1,       // return: land within ±2 / risk: one fewer card
        };

        public static readonly ItemDefinition Overdraft = new ItemDefinition
        {
            Id = "overdraft",
            WinLow = -3, WinHigh = 0, InterestRateMul = 1.5,    // return: may undershoot to -3 / risk: +50% interest
        };

        public static readonly ItemDefinition CreditLine = new ItemDefinition
        {
            Id = "credit_line",
            HandSizeDelta = 1, InterestRateMul = 1.2,           // return: +1 hand / risk: +20% interest
        };

        public static readonly ItemDefinition LateFee = new ItemDefinition
        {
            Id = "late_fee",
            TurnsDelta = -1, InterestRateMul = 0.5,             // return: half interest / risk: one fewer turn
        };

        public static readonly ItemDefinition StandingOrder = new ItemDefinition
        {
            Id = "standing_order",
            LastTurnAutoDeduct = 5,                             // return: guaranteed -5 to land on / risk: forced, plan around it
        };

        // ---- Round 2 (Docs/아이템_아이디어.md §4) — same 6 fields, no engine work ----

        public static readonly ItemDefinition RoundingError = new ItemDefinition
        {
            Id = "rounding_error",
            WinHigh = 2, InterestRateMul = 1.15,                // overshoot-only band / small interest up
        };

        public static readonly ItemDefinition GracePeriod = new ItemDefinition
        {
            Id = "grace_period",
            TurnsDelta = 1, InterestRateMul = 1.25,             // +1 turn / interest up
        };

        public static readonly ItemDefinition DirectDebit = new ItemDefinition
        {
            Id = "direct_debit",
            LastTurnAutoDeduct = 9, HandSizeDelta = -1,         // big final-turn deduct / -1 hand
        };

        public static readonly ItemDefinition SilentPartner = new ItemDefinition
        {
            Id = "silent_partner",
            InterestRateMul = 0.4, HandSizeDelta = -2,          // big interest cut / -2 hand
        };

        public static readonly ItemDefinition FastHands = new ItemDefinition
        {
            Id = "fast_hands",
            HandSizeDelta = 1, TurnsDelta = -1,                 // +1 hand / -1 turn
        };

        public static readonly ItemDefinition NervousTeller = new ItemDefinition
        {
            Id = "nervous_teller",
            WinLow = -1, WinHigh = 1, TurnsDelta = -1,          // tight band / -1 turn (cheaper Laundry)
        };

        public static readonly ItemDefinition CreativeAccounting = new ItemDefinition
        {
            Id = "creative_accounting",
            WinHigh = 5, InterestRateMul = 1.6,                 // big overshoot band / big interest up
        };

        /// <summary>
        /// Aitem 15. Gambles a pick against the pool instead of choosing from it.
        /// Deliberately outside <see cref="All"/>: it is what a mystery resolves *from*,
        /// so leaving it out is what stops an envelope from ever resolving into another
        /// envelope, and stops a save from ever naming one.
        /// </summary>
        public static readonly ItemDefinition MysteryEnvelope = new ItemDefinition
        {
            Id = "mystery_envelope",
            ResolvesToRandomItem = true,
        };

        /// <summary>The real cores — everything that can be owned, saved, or rolled into.</summary>
        public static readonly ItemDefinition[] All =
        {
            LaundryMachine, Overdraft, CreditLine, LateFee, StandingOrder,
            RoundingError, GracePeriod, DirectDebit, SilentPartner, FastHands, NervousTeller, CreativeAccounting
        };

        /// <summary>What an item node can put on the table: the cores, plus the gamble.</summary>
        public static readonly ItemDefinition[] Offerable =
        {
            LaundryMachine, Overdraft, CreditLine, LateFee, StandingOrder,
            RoundingError, GracePeriod, DirectDebit, SilentPartner, FastHands, NervousTeller, CreativeAccounting,
            MysteryEnvelope
        };

        /// <summary>
        /// The item with this <see cref="ItemDefinition.Id"/>, or null if none matches.
        /// Saved runs store ids rather than the definitions themselves, so a build can
        /// be rebuilt from a save file — and an id that no longer exists (a core removed
        /// in a patch) is dropped rather than crashing the load.
        /// </summary>
        public static ItemDefinition ById(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (ItemDefinition it in All)
                if (it.Id == id) return it;
            return null;
        }
    }
}
