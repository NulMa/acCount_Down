using System;
using System.Collections.Generic;
using AccountDown.Core;

namespace BalanceHarness
{
    /// <summary>
    /// Difficulty probe for acCount Down. Core has no UnityEngine dependency, so we
    /// can run thousands of generated accounts outside the editor.
    ///
    /// Reports, per tier:
    ///   gen      — how often the generator found a solvable account at all
    ///   greedy   — how often the brain-dead greedy player already wins (triviality)
    ///   forgive  — of the distinct opening plays available, what fraction still
    ///              leave the account winnable. This is the real cruelty metric:
    ///              a 1-in-8 opening means one wrong click and the run is dead.
    /// </summary>
    internal static class Program
    {
        private const int Samples = 300;

        private static void Main()
        {
            Console.WriteLine("tier | gen%  greedy% | turns hand deck  bal      int   plan | forgive%  dead-open%");
            Console.WriteLine("-----+---------------+--------------------------------------+---------------------");

            // Base tiers 0-4 with full-search forgiveness; higher tiers (audits reach 8)
            // are covered gen%-only by CheckAuditRun, whose full search is too slow.
            for (int tier = 0; tier < 5; tier++)
            {
                GenParams p = AccountGenerator.ForTier(tier);
                int made = 0, greedy = 0, deadOpen = 0;
                double forgiveSum = 0;

                for (int s = 0; s < Samples; s++)
                {
                    AccountConfig cfg = AccountGenerator.Generate(Mix(12345, tier, s), tier);
                    if (cfg == null) continue;
                    made++;

                    if (HeuristicPlayer.GreedyWins(cfg)) greedy++;

                    (int ok, int total) = OpeningForgiveness(cfg);
                    if (total > 0)
                    {
                        forgiveSum += (double)ok / total;
                        if (ok <= 1) deadOpen++;
                    }
                }

                Console.WriteLine(
                    "  {0}  | {1,4:0.0} {2,6:0.0} | {3,4} {4,4} {5,4} {6,3}-{7,-3} {8,5:0.00} {9,5} | {10,7:0.0} {11,10:0.0}",
                    tier,
                    100.0 * made / Samples,
                    made == 0 ? 0 : 100.0 * greedy / made,
                    p.Turns, p.HandSize, p.DeckSize, p.MinBalance, p.MaxBalance,
                    p.InterestRate, p.RequirePlanning ? "yes" : "no",
                    made == 0 ? 0 : 100.0 * forgiveSum / made,
                    made == 0 ? 0 : 100.0 * deadOpen / made);
            }

            Console.WriteLine();
            SampleLines();
            Console.WriteLine();
            CheckAuditRun();
            Console.WriteLine();
            CheckTutorial();
        }

        /// <summary>
        /// Walk a full 3-audit / 15-account run the way RunManager does: tier =
        /// pos-in-audit + audit*2. Every account must be solvable under the gate, or a
        /// real run could dead-end. Reports the tier and forgiveness per slot.
        /// </summary>
        private static void CheckAuditRun()
        {
            // gen% only: solvability is what matters here and the tier table above
            // already reports forgiveness per tier. Full-search forgiveness at tier 8
            // is far too slow to run 15 times.
            Console.WriteLine("audit run (3 audits x 5 accounts, tier = pos + audit*2)");
            Console.WriteLine("audit acct tier | gen%");
            Console.WriteLine("-----------------+------");

            for (int audit = 0; audit < 3; audit++)
            {
                for (int pos = 0; pos < 5; pos++)
                {
                    int tier = Math.Min(pos + audit * 2, 6);   // matches RunManager's cap
                    // Few samples: each high-tier generation runs the solver to
                    // exhaustion, so a large N here takes minutes.
                    const int n = 30;
                    int made = 0;
                    for (int s = 0; s < n; s++)
                        if (AccountGenerator.Generate(Mix(7000 + audit, tier, s), tier) != null) made++;
                    Console.WriteLine("  {0}    {1}    {2}  | {3,4:0.0}",
                        audit + 1, pos + 1, tier, 100.0 * made / n);
                }
            }
        }

        /// <summary>
        /// The tutorial account is hand-authored, so it never goes through the
        /// generator's solver gate. Verify it here instead: it must be winnable, and
        /// forgiving enough that a first-timer cannot dead-end while being taught.
        /// Keep in sync with GameBoardView.TutorialAccount().
        /// </summary>
        private static void CheckTutorial()
        {
            var cfg = new AccountConfig(25, 0.0, 6, 3, new[] { 10, 4, 6, 3, 7, 5, 2 }, false);

            bool solvable = AccountSolver.TrySolve(cfg, out List<int> line);
            (int ok, int total) = OpeningForgiveness(cfg);

            Console.WriteLine("tutorial account: bal {0} turns {1} hand {2}",
                cfg.InitialBalance, cfg.Turns, cfg.HandSize);
            Console.WriteLine("  solvable  : {0}  (line: {1}, {2} cards)",
                solvable, string.Join(" ", line), line.Count);
            Console.WriteLine("  forgiving : {0}/{1} opening plays still win", ok, total);
            if (!solvable || ok < total)
                Console.WriteLine("  WARNING: a first-timer can dead-end here.");
        }

        /// <summary>
        /// How many of the distinct opening plays (card value x steer) keep the
        /// account winnable, out of how many were available.
        /// </summary>
        private static (int ok, int total) OpeningForgiveness(AccountConfig cfg)
        {
            var root = new GameSession(cfg, null, null);
            var tried = new HashSet<int>();
            int ok = 0, total = 0;

            IReadOnlyList<Card> hand = root.Hand;
            for (int i = 0; i < hand.Count; i++)
            {
                if (!tried.Add(hand[i].Value)) continue;
                bool anyModeSurvives = false;
                foreach (DrawMode mode in new[] { DrawMode.Defensive, DrawMode.Aggressive })
                {
                    GameSession child = root.Clone();
                    child.PlayCard(i, mode, true);
                    if (Winnable(child, new HashSet<string>())) { anyModeSurvives = true; break; }
                }
                total++;
                if (anyModeSurvives) ok++;
            }
            return (ok, total);
        }

        /// <summary>DFS mirror of AccountSolver.Search, which is private to Core.</summary>
        private static bool Winnable(GameSession g, HashSet<string> visited)
        {
            if (g.Status == GameStatus.Won) return true;
            if (g.IsOver) return false;
            if (!visited.Add(g.StateSignature())) return false;

            var tried = new HashSet<int>();
            IReadOnlyList<Card> hand = g.Hand;
            for (int i = 0; i < hand.Count; i++)
            {
                if (!tried.Add(hand[i].Value)) continue;
                foreach (DrawMode mode in new[] { DrawMode.Defensive, DrawMode.Aggressive })
                {
                    GameSession child = g.Clone();
                    child.PlayCard(i, mode, true);
                    if (Winnable(child, visited)) return true;
                }
            }
            return false;
        }

        /// <summary>Print a few real accounts so the numbers above stay concrete.</summary>
        private static void SampleLines()
        {
            Console.WriteLine("sample accounts (tier: balance / turns / deck -> winning line)");
            for (int tier = 0; tier < 5; tier++)
            {
                AccountConfig cfg = AccountGenerator.Generate(Mix(999, tier, 7), tier);
                if (cfg == null) { Console.WriteLine("  t{0}: <generation failed>", tier); continue; }

                AccountSolver.TrySolve(cfg, out List<int> line);
                Console.WriteLine("  t{0}: bal {1,3}  turns {2}  deck [{3}]  -> play [{4}]",
                    tier, cfg.InitialBalance, cfg.Turns,
                    string.Join(" ", cfg.DeckValues), string.Join(" ", line));
            }
        }

        private static int Mix(int a, int b, int c)
        {
            unchecked
            {
                uint h = (uint)a * 2654435761u;
                h ^= (uint)b + 0x9E3779B9u + (h << 6) + (h >> 2);
                h ^= (uint)c + 0x85EBCA6Bu + (h << 6) + (h >> 2);
                return (int)(h & 0x7FFFFFFF);
            }
        }
    }
}
