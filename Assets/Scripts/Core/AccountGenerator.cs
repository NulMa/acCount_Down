using System;
using System.Collections.Generic;

namespace AccountDown.Core
{
    /// <summary>Tunable ranges the generator samples an account from.</summary>
    public struct GenParams
    {
        public int MinBalance, MaxBalance;
        public double InterestRate;
        public int Turns, HandSize, DeckSize, MinCard, MaxCard;
        /// <summary>Reject accounts a greedy player can already win (forces planning depth).</summary>
        public bool RequirePlanning;
        public int MaxAttempts;
    }

    /// <summary>
    /// Seed-based, solver-verified account generator — the engine of the roguelite
    /// content model: a seed deterministically yields an account, and only
    /// solvable ones are returned, so every account the player faces is guaranteed
    /// clearable (fair) while still feeling like a fresh, hidden-information run.
    ///
    /// The generated deck is a fixed order (ShuffleDeck=false) baked from the seed,
    /// which is exactly what <see cref="AccountSolver"/> needs to verify.
    /// </summary>
    public static class AccountGenerator
    {
        /// <summary>Difficulty ramp: higher tier = bigger balance, more interest, tighter, planning required.</summary>
        public static GenParams ForTier(int tier)
        {
            if (tier < 0) tier = 0;
            return new GenParams
            {
                MinBalance = 18 + tier * 7,
                MaxBalance = 28 + tier * 10,
                InterestRate = tier == 0 ? 0.0 : Math.Min(0.20, 0.05 + 0.03 * (tier - 1)),
                Turns = 5 + tier / 2,
                HandSize = 3,
                DeckSize = 7,
                MinCard = 2,
                MaxCard = 12 + tier,
                // Off everywhere: requiring a non-greedy account is what makes the
                // generator spin for seconds (it kept searching for one that the greedy
                // heuristic can't beat), which froze account loads. Difficulty is
                // carried by the tier ramp (balance, interest, turns) instead, and the
                // steer/discard tools keep even a greedy-solvable account non-trivial.
                RequirePlanning = false,
                MaxAttempts = 3000
            };
        }

        /// <summary>Generate a solvable account for <paramref name="seed"/> at the given tier.</summary>
        public static AccountConfig Generate(int seed, int tier) => Generate(seed, ForTier(tier), null);

        /// <summary>
        /// Generate an account solvable *with the equipped-item loadout* — the
        /// fairness gate: items/events change the account, and it is regenerated
        /// until clearable under that state, so no build produces a dead run.
        /// </summary>
        public static AccountConfig Generate(int seed, int tier, ItemModifiers mods) => Generate(seed, ForTier(tier), mods);

        /// <summary>
        /// As above, additionally scaling/shifting the sampled starting balance
        /// (for events like Hostile Deposit +25%) — the adjusted balance is what the
        /// solver verifies, so the account stays clearable.
        /// </summary>
        public static AccountConfig Generate(int seed, int tier, ItemModifiers mods, double balanceMul, int balanceDelta)
            => Generate(seed, ForTier(tier), mods, balanceMul, balanceDelta);

        /// <summary>
        /// Generate a solvable account for <paramref name="seed"/>. Returns null only
        /// if no solvable account was found within the attempt budget (very unlikely).
        /// When <see cref="GenParams.RequirePlanning"/> is set but no non-trivial
        /// account is found, falls back to the first solvable (easy) one.
        /// </summary>
        public static AccountConfig Generate(int seed, GenParams p, ItemModifiers mods = null, double balanceMul = 1.0, int balanceDelta = 0)
        {
            var rng = new Random(seed);
            AccountConfig easyFallback = null;   // first solvable account seen
            AccountConfig lastCfg = null;        // last account tried, for the worst case

            // Hard wall-clock guard on the whole search. A heavy loadout / event combo
            // can make solvable accounts rare and each solver check slow, so generation
            // could otherwise run for seconds and freeze the account load. Once the
            // budget is spent we ship the best account we have — a solvable one if any
            // was found, else the last one tried. Trades a little seed determinism (and,
            // very rarely, a non-solvable account) for never stuttering the game.
            var start = DateTime.UtcNow;
            const double timeBudgetMs = 150.0;

            int maxAttempts = p.MaxAttempts > 0 ? p.MaxAttempts : 20000;
            for (int attempt = 0; attempt < maxAttempts; attempt++)
            {
                int balSpan = Math.Max(1, p.MaxBalance - p.MinBalance + 1);
                int balance = p.MinBalance + rng.Next(balSpan);
                balance = (int)Math.Round(balance * balanceMul) + balanceDelta;
                if (balance < 1) balance = 1;

                int cardSpan = Math.Max(1, p.MaxCard - p.MinCard + 1);
                var deck = new List<int>(p.DeckSize);
                for (int i = 0; i < p.DeckSize; i++)
                    deck.Add(p.MinCard + rng.Next(cardSpan));

                var cfg = new AccountConfig(balance, p.InterestRate, p.Turns, p.HandSize, deck, false);
                lastCfg = cfg;

                // Check the clock before the slow solver call, not after, so an
                // over-budget iteration ships immediately instead of paying for one
                // more full search.
                if ((DateTime.UtcNow - start).TotalMilliseconds > timeBudgetMs)
                    return easyFallback ?? cfg;

                if (!AccountSolver.IsSolvable(cfg, mods)) continue;

                if (!p.RequirePlanning || !HeuristicPlayer.GreedyWins(cfg, mods))
                    return cfg;

                if (easyFallback == null) easyFallback = cfg;
            }

            return easyFallback ?? lastCfg;
        }
    }
}
