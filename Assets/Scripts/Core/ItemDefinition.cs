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
            Id = "laundry_machine", Name = "세탁기",
            Flavor = "적당히 깨끗하면 깨끗한 거다.",
            WinLow = -2, WinHigh = 2, HandSizeDelta = -1,       // return: land within ±2 / risk: one fewer card
        };

        public static readonly ItemDefinition Overdraft = new ItemDefinition
        {
            Id = "overdraft", Name = "마이너스 통장",
            Flavor = "은행은 빌려준다. 은행은 반드시 받아간다.",
            WinLow = -3, WinHigh = 0, InterestRateMul = 1.5,    // return: may undershoot to -3 / risk: +50% interest
        };

        public static readonly ItemDefinition CreditLine = new ItemDefinition
        {
            Id = "credit_line", Name = "한도 증액",
            Flavor = "테이블 위에 카드가 늘었다. 테이블 밑은 더 뜨거워졌다.",
            HandSizeDelta = 1, InterestRateMul = 1.2,           // return: +1 hand / risk: +20% interest
        };

        public static readonly ItemDefinition LateFee = new ItemDefinition
        {
            Id = "late_fee", Name = "연체료 지름길",
            Flavor = "수수료를 내라. 기다림은 건너뛴다.",
            TurnsDelta = -1, InterestRateMul = 0.5,             // return: half interest / risk: one fewer turn
        };

        public static readonly ItemDefinition StandingOrder = new ItemDefinition
        {
            Id = "standing_order", Name = "자동이체",
            Flavor = "알아서 빠져나간다. 준비됐든 말든.",
            LastTurnAutoDeduct = 5,                             // return: guaranteed -5 to land on / risk: forced, plan around it
        };

        // ---- Round 2 (Docs/아이템_아이디어.md §4) — same 6 fields, no engine work ----

        public static readonly ItemDefinition RoundingError = new ItemDefinition
        {
            Id = "rounding_error", Name = "반올림 오차",
            Flavor = "마지막 3달러는 아무도 감사하지 않는다. 개굴, 그냥 넘어가자.",
            WinHigh = 2, InterestRateMul = 1.15,                // overshoot-only band / small interest up
        };

        public static readonly ItemDefinition GracePeriod = new ItemDefinition
        {
            Id = "grace_period", Name = "유예 기간",
            Flavor = "한 턴 더, 서비스다. 이 집은 기억력이 좋다.",
            TurnsDelta = 1, InterestRateMul = 1.25,             // +1 turn / interest up
        };

        public static readonly ItemDefinition DirectDebit = new ItemDefinition
        {
            Id = "direct_debit", Name = "자동 출금",
            Flavor = "알아서 한 덩이 물어뜯는다. 어느 카드였는지는 묻지 않는다.",
            LastTurnAutoDeduct = 9, HandSizeDelta = -1,         // big final-turn deduct / -1 hand
        };

        public static readonly ItemDefinition SilentPartner = new ItemDefinition
        {
            Id = "silent_partner", Name = "침묵의 동업자",
            Flavor = "이자를 반으로 깎아준다. 대신 네 카드 두 장도 챙겨간다.",
            InterestRateMul = 0.4, HandSizeDelta = -2,          // big interest cut / -2 hand
        };

        public static readonly ItemDefinition FastHands = new ItemDefinition
        {
            Id = "fast_hands", Name = "빠른 손",
            Flavor = "카드 한 장 더, 빠르게. 시계는 맞춰주지 않는다.",
            HandSizeDelta = 1, TurnsDelta = -1,                 // +1 hand / -1 turn
        };

        public static readonly ItemDefinition NervousTeller = new ItemDefinition
        {
            Id = "nervous_teller", Name = "불안한 창구직원",
            Flavor = "1달러쯤은 이쪽저쪽 봐준다, 네가 빠르기만 하다면.",
            WinLow = -1, WinHigh = 1, TurnsDelta = -1,          // tight band / -1 turn (cheaper Laundry)
        };

        public static readonly ItemDefinition CreativeAccounting = new ItemDefinition
        {
            Id = "creative_accounting", Name = "창의적 회계",
            Flavor = "장부를 제대로 어질러 놔라. 장부에 열이 오른다.",
            WinHigh = 5, InterestRateMul = 1.6,                 // big overshoot band / big interest up
        };

        public static readonly ItemDefinition[] All =
        {
            LaundryMachine, Overdraft, CreditLine, LateFee, StandingOrder,
            RoundingError, GracePeriod, DirectDebit, SilentPartner, FastHands, NervousTeller, CreativeAccounting
        };
    }
}
