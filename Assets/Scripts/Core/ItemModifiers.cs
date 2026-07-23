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

        public void Apply(ItemDefinition item)
        {
            if (item == null) return;
            WinLow += item.WinLow;
            WinHigh += item.WinHigh;
            HandSizeDelta += item.HandSizeDelta;
            TurnsDelta += item.TurnsDelta;
            InterestRateMul *= item.InterestRateMul;
            LastTurnAutoDeduct += item.LastTurnAutoDeduct;
        }

        public static ItemModifiers From(IEnumerable<ItemDefinition> items)
        {
            var m = new ItemModifiers();
            if (items != null)
                foreach (ItemDefinition it in items)
                    m.Apply(it);
            return m;
        }

        /// <summary>Compose with another set (e.g. loadout + one-shot event mods).</summary>
        public ItemModifiers Plus(ItemModifiers other)
        {
            if (other == null) return this;
            return new ItemModifiers
            {
                WinLow = WinLow + other.WinLow,
                WinHigh = WinHigh + other.WinHigh,
                HandSizeDelta = HandSizeDelta + other.HandSizeDelta,
                TurnsDelta = TurnsDelta + other.TurnsDelta,
                InterestRateMul = InterestRateMul * other.InterestRateMul,
                LastTurnAutoDeduct = LastTurnAutoDeduct + other.LastTurnAutoDeduct,
            };
        }
    }
}
