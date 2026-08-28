using System.Collections.Generic;
using Xunit;

namespace AccountDown.Core.Tests
{
    /// <summary>
    /// The solver prunes two ways: an admissible reach bound, and dropping branches whose
    /// preview says they lose. Both claim to remove only branches that could never win.
    ///
    /// The existing suite cannot catch a bad prune. A prune that is too aggressive makes
    /// the solver call solvable accounts unsolvable — the generator then quietly rejects
    /// them and picks others, so <see cref="SolverAndGeneratorTests.EveryGeneratedAccount_IsSolvable"/>
    /// still passes while difficulty silently drifts. So this file cross-checks the real
    /// solver against a deliberately naive one: no bound, no preview pruning, no
    /// memoization, no budget. Small accounts only, where exhaustive search is cheap.
    /// </summary>
    public class SolverPruningTests
    {
        /// <summary>Independent oracle. Slow and dumb on purpose — it must share no logic with the solver.</summary>
        private static bool BruteForce(GameSession g, int depth)
        {
            if (g.Status == GameStatus.Won) return true;
            if (g.IsOver) return false;
            if (depth <= 0) return false;

            for (int i = 0; i < g.Hand.Count; i++)
            {
                foreach (DrawMode mode in new[] { DrawMode.Defensive, DrawMode.Aggressive })
                {
                    GameSession child = g.Clone();
                    child.PlayCard(i, mode, true);
                    if (BruteForce(child, depth - 1)) return true;
                }
            }
            return false;
        }

        private static AccountConfig Small(System.Random rng)
        {
            int turns = 2 + rng.Next(3);          // 2..4
            var deck = new List<int>();
            for (int i = 0; i < 5; i++) deck.Add(1 + rng.Next(9));   // 1..9
            return new AccountConfig(1 + rng.Next(28), rng.Next(3) * 0.05, turns, 2, deck, false);
        }

        [Fact]
        public void PrunedSolverAgreesWithBruteForce()
        {
            var rng = new System.Random(20260827);
            var disagreements = new List<string>();

            for (int n = 0; n < 4000; n++)
            {
                AccountConfig cfg = Small(rng);

                bool solver = AccountSolver.IsSolvable(cfg);
                bool oracle = BruteForce(new GameSession(cfg), cfg.Turns);

                if (solver != oracle)
                    disagreements.Add(
                        $"balance={cfg.InitialBalance} turns={cfg.Turns} rate={cfg.InterestRate:0.00} " +
                        $"deck=[{string.Join(",", cfg.DeckValues)}] solver={solver} oracle={oracle}");

                if (disagreements.Count >= 5) break;
            }

            Assert.True(disagreements.Count == 0,
                "solver and brute force disagree — a prune is dropping winnable branches:\n  "
                + string.Join("\n  ", disagreements));
        }

        [Fact]
        public void PrunedSolverAgreesWithBruteForceUnderALoadout()
        {
            // A widened win band and a turn bonus both move the bound's goalposts, so the
            // loadout path needs its own cross-check.
            var mods = new ItemModifiers { WinLow = -3, WinHigh = 3, TurnsDelta = 1 };
            var rng = new System.Random(31415);
            var disagreements = new List<string>();

            for (int n = 0; n < 3000; n++)
            {
                AccountConfig cfg = Small(rng);

                bool solver = AccountSolver.IsSolvable(cfg, mods);
                bool oracle = BruteForce(new GameSession(cfg, null, mods), cfg.Turns + mods.TurnsDelta);

                if (solver != oracle)
                    disagreements.Add(
                        $"balance={cfg.InitialBalance} turns={cfg.Turns} " +
                        $"deck=[{string.Join(",", cfg.DeckValues)}] solver={solver} oracle={oracle}");

                if (disagreements.Count >= 5) break;
            }

            Assert.True(disagreements.Count == 0,
                "solver and brute force disagree under a loadout:\n  " + string.Join("\n  ", disagreements));
        }

        [Fact]
        public void ReportedWinningLineIsWellFormed()
        {
            // The line cannot be replayed for a win: it records face values but not the
            // steer chosen at each step, and a different steer deals a different hand. So
            // check the invariants that do survive — it exists, it fits inside the
            // countdown, and every value is a card this deck actually contains.
            var rng = new System.Random(2718);
            int checkedLines = 0;

            for (int n = 0; n < 600 && checkedLines < 200; n++)
            {
                AccountConfig cfg = Small(rng);
                if (!AccountSolver.TrySolve(cfg, out List<int> line)) continue;

                Assert.NotEmpty(line);
                Assert.True(line.Count <= cfg.Turns,
                    $"line is {line.Count} plays but the account allows {cfg.Turns}");

                foreach (int value in line)
                    Assert.Contains(value, cfg.DeckValues);

                checkedLines++;
            }

            Assert.True(checkedLines > 50, $"only {checkedLines} solvable accounts sampled — test is not exercising much");
        }
    }
}
