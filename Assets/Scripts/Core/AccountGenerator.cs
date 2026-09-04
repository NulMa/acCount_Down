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
        public static AccountConfig Generate(int seed, int tier, ItemModifiers mods,
                                             IReadOnlyList<StampDefinition> stamps = null)
            => Generate(seed, tier, mods, 1.0, 0, stamps);   // via the tier-retreating overload

        /// <summary>
        /// As above, additionally scaling/shifting the sampled starting balance
        /// (for events like Hostile Deposit +25%) — the adjusted balance is what the
        /// solver verifies, so the account stays clearable.
        /// </summary>
        public static AccountConfig Generate(int seed, int tier, ItemModifiers mods, double balanceMul, int balanceDelta,
                                             IReadOnlyList<StampDefinition> stamps = null)
        {
            // Retreat down the tiers rather than ship a dead account.
            //
            // The attempt-bounded search below can run out: under a harsh enough loadout
            // — a heavy build, a punishing event, a high ascension — solvable accounts at
            // this tier get rare, and its last-resort return hands back whatever it tried
            // last, which may not be clearable at all. That is the one thing the whole
            // fairness gate exists to prevent, and it fails silently: the player just
            // meets an account they cannot win and assumes they misplayed.
            //
            // Backing off a tier is the honest failure. An easier account than the ramp
            // asked for is a far smaller problem than an impossible one, and by tier 0 the
            // numbers are small enough that any loadout can clear them.
            for (int t = tier < 0 ? 0 : tier; t >= 0; t--)
            {
                AccountConfig cfg = Generate(seed, ForTier(t), mods, balanceMul, balanceDelta, stamps);
                if (cfg != null && AccountSolver.IsSolvable(cfg, mods)) return cfg;
            }

            // Nothing at any tier survived the balance adjustment, so drop that too.
            return Generate(seed, ForTier(0), mods, 1.0, 0, stamps);
        }

        /// <summary>
        /// Generate a solvable account for <paramref name="seed"/>. Returns null only
        /// if no solvable account was found within the attempt budget (very unlikely).
        /// When <see cref="GenParams.RequirePlanning"/> is set but no non-trivial
        /// account is found, falls back to the first solvable (easy) one.
        /// </summary>
        public static AccountConfig Generate(int seed, GenParams p, ItemModifiers mods = null,
                                             double balanceMul = 1.0, int balanceDelta = 0,
                                             IReadOnlyList<StampDefinition> stamps = null)
        {
            var rng = new Random(seed);
            AccountConfig easyFallback = null;   // first solvable account seen
            AccountConfig lastCfg = null;        // last account tried, for the worst case

            // Attempt count is the only guard, and deliberately so. This used to also
            // carry a 150ms wall-clock budget, which meant the account you got depended
            // on how busy the CPU was — the same seed could produce a different account
            // on a loaded machine, and the bail-out path could even ship an unsolvable
            // one. Counting attempts is machine-independent, so a seed now names exactly
            // one account. Keep it that way — never reintroduce a clock here.
            //
            // Bounding the cost is AccountSolver.NodeBudget's job: every check below is
            // O(nodes), not O(seconds).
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

                EnsureStampTargets(deck, stamps, p.MinCard, p.MaxCard, rng);
                AddForeignCards(deck, mods, p.MaxCard, rng);

                var cfg = new AccountConfig(balance, p.InterestRate, p.Turns, p.HandSize, deck, false);
                lastCfg = cfg;

                if (!AccountSolver.IsSolvable(cfg, mods)) continue;

                if (!p.RequirePlanning || !HeuristicPlayer.GreedyWins(cfg, mods))
                    return cfg;

                if (easyFallback == null) easyFallback = cfg;
            }

            return easyFallback ?? lastCfg;
        }

        /// <summary>
        /// Mix in the cards a core like the FX Booth buys from outside the ledger.
        ///
        /// The range is deliberately wider than a normal card's: 1 up to twice the tier's
        /// ceiling. A card drawn from the same range as every other card would just be an
        /// eighth card, which is a quieter version of a hand-size core. The point is the
        /// spread — sometimes the exact figure that closes the account, sometimes a 1, and
        /// sometimes something so large it only threatens to overshoot.
        ///
        /// Called from inside the attempt loop, before the solver check, for the same
        /// reason <see cref="EnsureStampTargets"/> is: the account has to be verified
        /// against the deck the player will actually hold. Adding the card afterwards
        /// would leave the fairness gate verifying a deck that never ships.
        /// </summary>
        private static void AddForeignCards(List<int> deck, ItemModifiers mods, int maxCard, Random rng)
        {
            if (mods == null || mods.DeckExtraCards <= 0) return;

            int ceiling = Math.Max(2, maxCard * 2);
            for (int i = 0; i < mods.DeckExtraCards; i++)
                deck.Add(1 + rng.Next(ceiling));
        }

        /// <summary>
        /// Make sure every stamp the run is carrying has something to press onto.
        ///
        /// A root only applies to a perfect square, and only 4, 9 and 16 are in range —
        /// so roughly one deck in five would contain none, and the player would spend a
        /// whole account with a third of their toolkit inert. That does not read as a
        /// puzzle constraint, it reads as a dead slot. Forcing one legal target turns the
        /// conditional operator into a piece to place: "this account has a 16 in it,
        /// where does the root go?"
        ///
        /// Runs before the solver check, so the account is verified with the deck the
        /// player will actually get. Deterministic: it draws from the same seeded rng, and
        /// the held stamps are part of the saved run, so a resumed run rebuilds the same
        /// deck.
        /// </summary>
        private static void EnsureStampTargets(
            List<int> deck, IReadOnlyList<StampDefinition> stamps, int minCard, int maxCard, Random rng)
        {
            if (stamps == null || stamps.Count == 0 || deck.Count == 0) return;

            for (int s = 0; s < stamps.Count; s++)
            {
                StampDefinition stamp = stamps[s];
                if (stamp == null) continue;

                bool hasTarget = false;
                for (int i = 0; i < deck.Count; i++)
                    if (stamp.CanApplyTo(deck[i])) { hasTarget = true; break; }
                if (hasTarget) continue;

                var legal = new List<int>();
                for (int v = minCard; v <= maxCard; v++)
                    if (stamp.CanApplyTo(v)) legal.Add(v);
                if (legal.Count == 0) continue;   // nothing in range works; leave the deck alone

                deck[rng.Next(deck.Count)] = legal[rng.Next(legal.Count)];
            }
        }
    }
}
