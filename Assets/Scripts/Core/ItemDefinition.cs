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
        public string Name;
        public string Flavor;

        // Win band widens from the default exact-0 to [WinLow, WinHigh].
        public int WinLow;       // <= 0 (allow undershoot / negative landing)
        public int WinHigh;      // >= 0 (allow overshoot landing)

        public int HandSizeDelta;
        public int TurnsDelta;
        public double InterestRateMul = 1.0;
        public int LastTurnAutoDeduct;   // forced subtraction on the final turn
    }

    /// <summary>The jam MVP item set (deterministic, solver-verifiable).</summary>
    public static class ItemLibrary
    {
        public static readonly ItemDefinition LaundryMachine = new ItemDefinition
        {
            Id = "laundry_machine", Name = "Laundry Machine",
            Flavor = "Close enough is clean enough.",
            WinLow = -2, WinHigh = 2, HandSizeDelta = -1,       // return: land within ±2 / risk: one fewer card
        };

        public static readonly ItemDefinition Overdraft = new ItemDefinition
        {
            Id = "overdraft", Name = "Overdraft",
            Flavor = "The bank lets you dip. The bank always collects.",
            WinLow = -3, WinHigh = 0, InterestRateMul = 1.5,    // return: may undershoot to -3 / risk: +50% interest
        };

        public static readonly ItemDefinition CreditLine = new ItemDefinition
        {
            Id = "credit_line", Name = "Credit Line Increase",
            Flavor = "More cards on the table. More heat under it.",
            HandSizeDelta = 1, InterestRateMul = 1.2,           // return: +1 hand / risk: +20% interest
        };

        public static readonly ItemDefinition LateFee = new ItemDefinition
        {
            Id = "late_fee", Name = "Late Fee Shortcut",
            Flavor = "Pay the fee, skip the wait.",
            TurnsDelta = -1, InterestRateMul = 0.5,             // return: half interest / risk: one fewer turn
        };

        public static readonly ItemDefinition StandingOrder = new ItemDefinition
        {
            Id = "standing_order", Name = "Standing Order",
            Flavor = "It pays itself down. Ready or not.",
            LastTurnAutoDeduct = 5,                             // return: guaranteed -5 to land on / risk: forced, plan around it
        };

        // ---- Round 2 (Docs/아이템_아이디어.md §4) — same 6 fields, no engine work ----

        public static readonly ItemDefinition RoundingError = new ItemDefinition
        {
            Id = "rounding_error", Name = "Rounding Error",
            Flavor = "Nobody audits the last three dollars. Ribbit and roll with it.",
            WinHigh = 2, InterestRateMul = 1.15,                // overshoot-only band / small interest up
        };

        public static readonly ItemDefinition GracePeriod = new ItemDefinition
        {
            Id = "grace_period", Name = "Grace Period",
            Flavor = "One more turn, on the house. The house remembers.",
            TurnsDelta = 1, InterestRateMul = 1.25,             // +1 turn / interest up
        };

        public static readonly ItemDefinition DirectDebit = new ItemDefinition
        {
            Id = "direct_debit", Name = "Direct Debit",
            Flavor = "It bites off a chunk on its own. Doesn't ask which card you wanted.",
            LastTurnAutoDeduct = 9, HandSizeDelta = -1,         // big final-turn deduct / -1 hand
        };

        public static readonly ItemDefinition SilentPartner = new ItemDefinition
        {
            Id = "silent_partner", Name = "Silent Partner",
            Flavor = "He halves your interest. He also cuts himself in on two of your cards.",
            InterestRateMul = 0.4, HandSizeDelta = -2,          // big interest cut / -2 hand
        };

        public static readonly ItemDefinition FastHands = new ItemDefinition
        {
            Id = "fast_hands", Name = "Fast Hands",
            Flavor = "One extra card, dealt fast. The clock doesn't slow to match.",
            HandSizeDelta = 1, TurnsDelta = -1,                 // +1 hand / -1 turn
        };

        public static readonly ItemDefinition NervousTeller = new ItemDefinition
        {
            Id = "nervous_teller", Name = "Nervous Teller",
            Flavor = "She'll fudge a dollar either way, if you're quick about it.",
            WinLow = -1, WinHigh = 1, TurnsDelta = -1,          // tight band / -1 turn (cheaper Laundry)
        };

        public static readonly ItemDefinition CreativeAccounting = new ItemDefinition
        {
            Id = "creative_accounting", Name = "Creative Accounting",
            Flavor = "Leave a real mess on the books. The books run a fever.",
            WinHigh = 5, InterestRateMul = 1.6,                 // big overshoot band / big interest up
        };

        public static readonly ItemDefinition[] All =
        {
            LaundryMachine, Overdraft, CreditLine, LateFee, StandingOrder,
            RoundingError, GracePeriod, DirectDebit, SilentPartner, FastHands, NervousTeller, CreativeAccounting
        };
    }
}
