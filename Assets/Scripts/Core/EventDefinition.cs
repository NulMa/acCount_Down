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
            Id = "hostile_deposit", Name = "적대적 입금",
            Flavor = "누군가 부탁한 적 없는 돈을 부쳤다. 보낸 주소는 없다.",
            A = new EventChoice { Label = "받는다", Detail = "다음 계좌 +25%, 대신 코어 하나 획득.", BalanceMul = 1.25, GrantRandomItem = true },
            B = new EventChoice { Label = "무시한다", Detail = "못 본 척한다." },
        };

        public static readonly EventDefinition OverdueNotice = new EventDefinition
        {
            Id = "overdue_notice", Name = "연체 통지",
            Flavor = "연잎에 붙은 빨간 딱지. 붉은 잉크로 '최종 통보'.",
            A = new EventChoice { Label = "벌금을 낸다", Detail = "다음 계좌 잔액 -8.", BalanceDelta = -8 },
            B = new EventChoice { Label = "무시한다", Detail = "다음 계좌 이자 x1.2.", NextAccountMods = new ItemModifiers { InterestRateMul = 1.2 } },
        };

        public static readonly EventDefinition CreditInquiry = new EventDefinition
        {
            Id = "credit_inquiry", Name = "신용 조회",
            Flavor = "양복쟁이가 장부를 넘겨보고 싶어한다. 양복은 누구든 불안하게 만든다.",
            A = new EventChoice { Label = "장부를 연다", Detail = "숨길 게 없다. (효과 없음)" },
            B = new EventChoice { Label = "뒷돈을 찔러준다", Detail = "다음 계좌 -15%, 대신 이자 x1.3.", BalanceMul = 0.85, NextAccountMods = new ItemModifiers { InterestRateMul = 1.3 } },
        };

        public static readonly EventDefinition AssetSeizure = new EventDefinition
        {
            Id = "asset_seizure", Name = "자산 압류 경고",
            Flavor = "이 계좌번호 주위를 맴돌고 있다는 소문이다. 빨리 정해라.",
            A = new EventChoice { Label = "안전하게 간다", Detail = "다음 계좌: ±2 안에 착지, 대신 잔액 +10.", NextAccountMods = new ItemModifiers { WinLow = -2, WinHigh = 2 }, BalanceDelta = 10 },
            B = new EventChoice { Label = "감수한다", Detail = "아무것도 바꾸지 않는다." },
        };

        public static readonly EventDefinition[] All = { HostileDeposit, OverdueNotice, CreditInquiry, AssetSeizure };
    }
}
