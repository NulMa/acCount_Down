using UnityEngine;

namespace AccountDown.App
{
    /// <summary>
    /// The board's numbers are small (a play value of 10, a balance of 25) so the game
    /// stays hand-solvable — but a mafia ledger should read in real money. These are
    /// display-only: they scale the raw integer by a thousand and dress it as currency.
    /// Logic never sees this; only the HUD does.
    /// </summary>
    public static class MoneyFormat
    {
        /// <summary>Full ledger form: 25 → "$25,000", -3 → "-$3,000", 0 → "$0".</summary>
        public static string Full(int n)
        {
            if (n == 0) return "$0";
            return (n < 0 ? "-$" : "$") + Mathf.Abs(n).ToString("N0") + ",000";
        }

        /// <summary>Compact form for repeated tokens (card faces, deck strip): 10 → "$10k".</summary>
        public static string Short(int n)
        {
            if (n == 0) return "$0";
            return (n < 0 ? "-$" : "$") + Mathf.Abs(n) + "k";
        }
    }
}
