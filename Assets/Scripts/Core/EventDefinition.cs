namespace AccountDown.Core
{
    /// <summary>One button of a 2-choice event node. Effects apply to the NEXT account.</summary>
    public sealed class EventChoice
    {
        public string Label;    // short button text
        public string Detail;   // player-facing effect summary

        /// <summary>Next account starting balance is scaled by this (1.0 = no change).</summary>
        public double BalanceMul = 1.0;
        /// <summary>Flat add/subtract to the next account's starting balance.</summary>
        public int BalanceDelta = 0;
        /// <summary>One-shot session modifiers applied to the next account only (nullable).</summary>
        public ItemModifiers NextAccountMods;
        /// <summary>Grant a random unowned core to the build (persistent).</summary>
        public bool GrantRandomItem;
    }

    /// <summary>A between-account event node: flavor + two mutually-exclusive choices.</summary>
    public sealed class EventDefinition
    {
        public string Id;
        public string Name;
        public string Flavor;
        public EventChoice A;
        public EventChoice B;
    }

    /// <summary>
    /// The MVP event pool (deterministic). All effects route through the account
    /// generation gate, so no choice can produce an unclearable stage.
    /// Names/flavor from Docs/이벤트_아이디어.md. Loan-shark events excluded (the
    /// boss IS a loan shark — see 기획서 §8).
    /// </summary>
    public static class EventLibrary
    {
        public static readonly EventDefinition HostileDeposit = new EventDefinition
        {
            Id = "hostile_deposit", Name = "Hostile Deposit",
            Flavor = "Someone wired you money you never asked for. No return address.",
            A = new EventChoice { Label = "Take It", Detail = "Next account +25%, but gain a core.", BalanceMul = 1.25, GrantRandomItem = true },
            B = new EventChoice { Label = "Ignore It", Detail = "Pretend you never saw it." },
        };

        public static readonly EventDefinition OverdueNotice = new EventDefinition
        {
            Id = "overdue_notice", Name = "Overdue Notice",
            Flavor = "A pink slip taped to the lily pad. 'FINAL NOTICE' in red ink.",
            A = new EventChoice { Label = "Pay the Fine", Detail = "Next account balance -8.", BalanceDelta = -8 },
            B = new EventChoice { Label = "Ignore It", Detail = "Next account interest x1.2.", NextAccountMods = new ItemModifiers { InterestRateMul = 1.2 } },
        };

        public static readonly EventDefinition CreditInquiry = new EventDefinition
        {
            Id = "credit_inquiry", Name = "Credit Inquiry",
            Flavor = "A suit wants to flip through your books. Suits make everyone nervous.",
            A = new EventChoice { Label = "Open the Books", Detail = "Nothing to hide. (No effect.)" },
            B = new EventChoice { Label = "Slip a Bribe", Detail = "Next account -15%, but interest x1.3.", BalanceMul = 0.85, NextAccountMods = new ItemModifiers { InterestRateMul = 1.3 } },
        };

        public static readonly EventDefinition AssetSeizure = new EventDefinition
        {
            Id = "asset_seizure", Name = "Asset Seizure Warning",
            Flavor = "Word is they're circling this account number. Decide fast.",
            A = new EventChoice { Label = "Play It Safe", Detail = "Next account: land within +/-2, but balance +10.", NextAccountMods = new ItemModifiers { WinLow = -2, WinHigh = 2 }, BalanceDelta = 10 },
            B = new EventChoice { Label = "Risk It", Detail = "Change nothing." },
        };

        public static readonly EventDefinition[] All = { HostileDeposit, OverdueNotice, CreditInquiry, AssetSeizure };
    }
}
