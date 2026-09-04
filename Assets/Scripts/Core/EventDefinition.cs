namespace AccountDown.Core
{
    /// <summary>One button of a 2-choice event node. Effects apply to the NEXT account.</summary>
    public sealed class EventChoice
    {
        /// <summary>String-table prefix for this choice, e.g. "event.hostile_deposit.a".</summary>
        public string Key;

        /// <summary>Short button text, resolved from the string table.</summary>
        public string Label => Loc.T(Key + ".label");

        /// <summary>Player-facing effect summary, resolved from the string table.</summary>
        public string Detail => Loc.T(Key + ".detail");

        /// <summary>Next account starting balance is scaled by this (1.0 = no change).</summary>
        public double BalanceMul = 1.0;
        /// <summary>Flat add/subtract to the next account's starting balance.</summary>
        public int BalanceDelta = 0;
        /// <summary>One-shot session modifiers applied to the next account only (nullable).</summary>
        public ItemModifiers NextAccountMods;
        /// <summary>Grant a random unowned core to the build (persistent).</summary>
        public bool GrantRandomItem;

        /// <summary>
        /// Take one of the build's cores away. No-op on an empty build, which is why a
        /// choice offering this has to be presentable as "nothing to pledge" too.
        /// </summary>
        public bool LoseRandomItem;

        /// <summary>
        /// A multiplier folded into the interest rate for the whole rest of the run, not
        /// just the next account. 1.0 leaves it alone.
        ///
        /// Multiplicative, unlike core interest which stacks additively — cores are
        /// collected several a run and compounding them would run away, whereas this is
        /// a single deliberate weight the player accepted once.
        /// </summary>
        public double PersistentInterestMul = 1.0;

        /// <summary>
        /// Carry the balance left on the table when the last account landed into the
        /// starting balance of the next one — Revolving Credit's "Roll It Over".
        ///
        /// Rides on the existing pending-balance machinery, so the generator verifies the
        /// adjusted account exactly as it already does for Hostile Deposit. Worth knowing
        /// that it is a no-op on a build that has not widened the win band: landing is
        /// exact-zero by default, so there is no error to roll. The choice is still
        /// honest — it says it carries the error, and the error is zero.
        /// </summary>
        public bool CarryLandingError;
    }

    /// <summary>A between-account event node: flavor + two mutually-exclusive choices.</summary>
    public sealed class EventDefinition
    {
        public string Id;

        /// <summary>Display name, resolved from the string table by <see cref="Id"/>.</summary>
        public string Name => Loc.T("event." + Id + ".name");

        /// <summary>Flavor line, resolved from the string table by <see cref="Id"/>.</summary>
        public string Flavor => Loc.T("event." + Id + ".flavor");

        public EventChoice A;
        public EventChoice B;
    }

    /// <summary>
    /// The MVP event pool (deterministic). All effects route through the account
    /// generation gate, so no choice can produce an unclearable stage.
    /// Names/flavor live in Assets/Resources/Localization (see <see cref="Loc"/>);
    /// the copy originates from Docs/이벤트_아이디어.md. Loan-shark events excluded
    /// (the boss IS a loan shark — see 기획서 §8).
    /// </summary>
    public static class EventLibrary
    {
        public static readonly EventDefinition HostileDeposit = new EventDefinition
        {
            Id = "hostile_deposit",
            A = new EventChoice { Key = "event.hostile_deposit.a", BalanceMul = 1.25, GrantRandomItem = true },
            B = new EventChoice { Key = "event.hostile_deposit.b" },
        };

        public static readonly EventDefinition OverdueNotice = new EventDefinition
        {
            Id = "overdue_notice",
            A = new EventChoice { Key = "event.overdue_notice.a", BalanceDelta = -8 },
            B = new EventChoice { Key = "event.overdue_notice.b", NextAccountMods = new ItemModifiers { InterestRateMul = 1.2 } },
        };

        public static readonly EventDefinition CreditInquiry = new EventDefinition
        {
            Id = "credit_inquiry",
            A = new EventChoice { Key = "event.credit_inquiry.a" },
            B = new EventChoice { Key = "event.credit_inquiry.b", BalanceMul = 0.85, NextAccountMods = new ItemModifiers { InterestRateMul = 1.3 } },
        };

        public static readonly EventDefinition AssetSeizure = new EventDefinition
        {
            Id = "asset_seizure",
            A = new EventChoice { Key = "event.asset_seizure.a", NextAccountMods = new ItemModifiers { WinLow = -2, WinHigh = 2 }, BalanceDelta = 10 },
            B = new EventChoice { Key = "event.asset_seizure.b" },
        };

        // ---- Round 2 (Docs/이벤트_아이디어.md §2) — no new hooks needed ----
        //
        // A narrowing band is expressed as a positive WinLow / negative WinHigh. On its
        // own that would invert the band; ItemModifiers.BandLow/BandHigh clamp it back to
        // exact-zero, so narrowing only bites a build that widened the band in the first
        // place — which is what the design says it should do.

        public static readonly EventDefinition WireTransfer = new EventDefinition
        {
            Id = "wire_transfer",
            A = new EventChoice
            {
                Key = "event.wire_transfer.a",
                BalanceDelta = -6,
                NextAccountMods = new ItemModifiers { WinLow = 1, WinHigh = -1 },
            },
            B = new EventChoice { Key = "event.wire_transfer.b" },
        };

        public static readonly EventDefinition DividendPayout = new EventDefinition
        {
            Id = "dividend_payout",
            A = new EventChoice { Key = "event.dividend_payout.a", BalanceDelta = 7, GrantRandomItem = true },
            B = new EventChoice
            {
                Key = "event.dividend_payout.b",
                NextAccountMods = new ItemModifiers { InterestRateMul = 0.85 },
            },
        };

        public static readonly EventDefinition SafeDepositFee = new EventDefinition
        {
            Id = "safe_deposit_fee",
            A = new EventChoice
            {
                Key = "event.safe_deposit_fee.a",
                BalanceDelta = -5,
                NextAccountMods = new ItemModifiers { WinLow = -1, WinHigh = 1 },
            },
            B = new EventChoice
            {
                Key = "event.safe_deposit_fee.b",
                NextAccountMods = new ItemModifiers { WinLow = 1, WinHigh = -1 },
            },
        };

        public static readonly EventDefinition CollateralPledge = new EventDefinition
        {
            Id = "collateral_pledge",
            A = new EventChoice { Key = "event.collateral_pledge.a", BalanceMul = 0.8, LoseRandomItem = true },
            B = new EventChoice { Key = "event.collateral_pledge.b" },
        };

        public static readonly EventDefinition Guarantor = new EventDefinition
        {
            Id = "guarantor",
            A = new EventChoice { Key = "event.guarantor.a", GrantRandomItem = true, PersistentInterestMul = 1.1 },
            B = new EventChoice { Key = "event.guarantor.b" },
        };

        /// <summary>
        /// The anchor event (기획 §2.1): settle the books tonight, or let them ride.
        ///
        /// "Roll It Over" is deliberately near-nothing on a build that has not widened
        /// the win band — landing is exact-zero, so the error it carries is zero. That is
        /// the design, not a gap: it becomes a real decision only once you are carrying a
        /// core that lets you land loose, which is precisely when settling has a cost.
        /// </summary>
        public static readonly EventDefinition RevolvingCredit = new EventDefinition
        {
            Id = "revolving_credit",
            A = new EventChoice { Key = "event.revolving_credit.a", CarryLandingError = true },
            B = new EventChoice
            {
                Key = "event.revolving_credit.b",
                NextAccountMods = new ItemModifiers { SkipInterestTurns = 1 },
            },
        };

        public static readonly EventDefinition[] All =
        {
            HostileDeposit, OverdueNotice, CreditInquiry, AssetSeizure,
            WireTransfer, DividendPayout, SafeDepositFee,
            CollateralPledge, Guarantor, RevolvingCredit,
        };

        /// <summary>The event with this <see cref="EventDefinition.Id"/>, or null.</summary>
        public static EventDefinition ById(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (EventDefinition e in All)
                if (e.Id == id) return e;
            return null;
        }
    }
}
