using System.Collections.Generic;
using Xunit;

namespace AccountDown.Core.Tests
{
    /// <summary>
    /// The fairness contract: the generator only ships accounts the solver says are
    /// clearable with the loadout you actually hold. These tests pinned that contract
    /// down through the T-02 rework (StateHash, copy constructor, no wall clock).
    /// </summary>
    public class SolverAndGeneratorTests
    {
        private static AccountConfig Config(
            int balance, double rate, int turns, int handSize, params int[] deck)
            => new AccountConfig(balance, rate, turns, handSize, new List<int>(deck), false);

        // ---- Solver ----

        [Fact]
        public void Solver_FindsTheObviousLine()
        {
            Assert.True(AccountSolver.TrySolve(Config(10, 0.0, 3, 2, 10, 4, 3), out List<int> line));
            Assert.NotEmpty(line);
        }

        [Fact]
        public void Solver_RejectsAnUnreachableAccount()
        {
            // Every card overshoots and no combination lands on 0.
            Assert.False(AccountSolver.IsSolvable(Config(5, 0.0, 3, 2, 9, 8, 7)));
        }

        [Fact]
        public void Solver_IsUndefinedForShuffledDecks()
        {
            // Documented precondition: a shuffled deck has no deterministic draw order,
            // so the answer would be meaningless. It reports false rather than guessing.
            var shuffled = new AccountConfig(10, 0.0, 3, 2, new List<int> { 10, 4, 3 }, true);
            Assert.False(AccountSolver.IsSolvable(shuffled));
        }

        [Fact]
        public void Solver_AccountsForTheEquippedLoadout()
        {
            // 11 overshoots a balance of 10 on a [0,0] band, but a widened band clears it.
            AccountConfig cfg = Config(10, 0.0, 2, 2, 11, 4);
            Assert.False(AccountSolver.IsSolvable(cfg));
            Assert.True(AccountSolver.IsSolvable(cfg, new ItemModifiers { WinLow = -2, WinHigh = 0 }));
        }

        // ---- The fairness contract ----

        [Fact]
        public void EveryGeneratedAccount_IsSolvable()
        {
            // This is the promise the whole roguelite rests on. It used to be load-
            // sensitive: AccountGenerator gave up on a 150ms wall-clock budget and
            // shipped "the best account so far", which could be an unsolvable one.
            // T-02 removed that budget, so this is now a genuine invariant rather than
            // a coin flip. A failure here means the fairness gate is broken.
            for (int seed = 0; seed < 300; seed++)
            {
                for (int tier = 0; tier <= 5; tier++)
                {
                    AccountConfig cfg = AccountGenerator.Generate(seed, tier, null);
                    Assert.NotNull(cfg);
                    Assert.True(AccountSolver.IsSolvable(cfg),
                        $"unsolvable account shipped for seed {seed} tier {tier}");
                }
            }
        }

        [Fact]
        public void DifficultyKeepsRisingAcrossAWholeRun()
        {
            // The tier cap of 5 used to flatten a 3x5 run from account 11 onward, so the
            // last third played the same as the middle. T-03 lifted it; this pins that
            // the ramp actually reaches the end of the run.
            var run = new RunManager(4242, 3, 5);
            var balances = new List<int>();

            while (!run.RunComplete)
            {
                balances.Add(run.CurrentAccount().InitialBalance);
                run.Advance();
            }

            Assert.Equal(15, balances.Count);

            // Compare audits rather than adjacent accounts: difficulty resets a little at
            // each audit's warm-up by design, so it is the audit-over-audit trend that
            // has to climb.
            int first = 0, last = 0;
            for (int i = 0; i < 5; i++) first += balances[i];
            for (int i = 10; i < 15; i++) last += balances[i];

            Assert.True(last > first,
                $"final audit is not harder than the first ({last} vs {first}) — is the tier cap biting again?");
        }

        [Fact]
        public void GeneratedAccounts_RespectTheTierCurve()
        {
            AccountConfig low = AccountGenerator.Generate(12345, 0, null);
            AccountConfig high = AccountGenerator.Generate(12345, 5, null);

            Assert.True(high.InitialBalance > low.InitialBalance);
            Assert.True(high.InterestRate > low.InterestRate);
            Assert.Equal(0.0, low.InterestRate);   // tier 0 is the interest-free warm-up
        }

        // ---- Determinism (T-02) ----

        [Fact]
        public void Generation_StaysFastEnoughToNotStutterAnAccountLoad()
        {
            // The wall-clock budget T-02 removed was there to stop a slow generation from
            // freezing the load. Attempt count replaces it, so the cost has to be checked
            // rather than assumed. Bound is deliberately loose — this guards against a
            // return to seconds-long generation, not against normal machine noise.
            double worstMs = 0;
            int worstSeed = -1, worstTier = -1;

            // Covers the whole range RunManager can now ask for, not just the old cap of
            // 5 — the point of lifting it was that high tiers stopped being expensive.
            for (int seed = 0; seed < 200; seed++)
            {
                for (int tier = 0; tier <= 10; tier++)
                {
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    AccountGenerator.Generate(seed, tier, null);
                    sw.Stop();
                    if (sw.Elapsed.TotalMilliseconds > worstMs)
                    {
                        worstMs = sw.Elapsed.TotalMilliseconds;
                        worstSeed = seed;
                        worstTier = tier;
                    }
                }
            }

            // 400ms, not the 100ms this started at. The number is a regression tripwire,
            // not a performance target: what it exists to catch is generation going back
            // to the ~3,700ms it cost at tier 10 before the solver's reach bound. On an
            // idle machine the real figure is ~40ms; with the Unity editor playing in the
            // background the same code measures 110-140ms, and a threshold that fails on
            // that is measuring the machine rather than the code.
            Assert.True(worstMs < 400.0,
                $"worst generation took {worstMs:F1}ms (seed {worstSeed}, tier {worstTier})");
        }

        [Fact]
        public void SameSeed_ProducesTheSameAccount()
        {
            // The inspector tooltip promises "non-zero = reproducible run". That was a
            // lie while generation carried a wall-clock budget: the same seed could
            // yield different accounts depending on machine load. T-02 made it true.
            // Guarding it here so nobody reintroduces a clock to stop a slow load.
            for (int tier = 0; tier <= 5; tier++)
            {
                AccountConfig first = AccountGenerator.Generate(777, tier, null);
                for (int repeat = 0; repeat < 20; repeat++)
                {
                    AccountConfig again = AccountGenerator.Generate(777, tier, null);
                    Assert.Equal(first.InitialBalance, again.InitialBalance);
                    Assert.Equal(first.Turns, again.Turns);
                    Assert.Equal(first.InterestRate, again.InterestRate);
                    Assert.Equal(first.DeckValues, again.DeckValues);
                }
            }
        }
    }

    /// <summary>
    /// Cores stack additively so two "+50% interest" pickups give x2.0, not x2.25 —
    /// the guard against an interest runaway (ItemModifiers.cs:27-29).
    /// </summary>
    public class ItemModifierTests
    {
        [Fact]
        public void InterestMultipliers_StackAdditively()
        {
            var combined = new ItemModifiers { InterestRateMul = 1.5 }
                .Plus(new ItemModifiers { InterestRateMul = 1.5 });
            Assert.Equal(2.0, combined.InterestRateMul, 6);
        }

        [Fact]
        public void IdentityModifiers_ChangeNothing()
        {
            var identity = new ItemModifiers();
            Assert.Equal(0, identity.WinLow);
            Assert.Equal(0, identity.WinHigh);
            Assert.Equal(0, identity.HandSizeDelta);
            Assert.Equal(0, identity.TurnsDelta);
            Assert.Equal(1.0, identity.InterestRateMul, 6);
            Assert.Equal(0, identity.LastTurnAutoDeduct);
        }

        [Fact]
        public void Plus_ComposesEveryField()
        {
            var a = new ItemModifiers { WinLow = -1, WinHigh = 1, HandSizeDelta = 1, TurnsDelta = 2, LastTurnAutoDeduct = 3 };
            var b = new ItemModifiers { WinLow = -2, WinHigh = 2, HandSizeDelta = -1, TurnsDelta = 1, LastTurnAutoDeduct = 4 };
            ItemModifiers sum = a.Plus(b);

            Assert.Equal(-3, sum.WinLow);
            Assert.Equal(3, sum.WinHigh);
            Assert.Equal(0, sum.HandSizeDelta);
            Assert.Equal(3, sum.TurnsDelta);
            Assert.Equal(7, sum.LastTurnAutoDeduct);
        }

        [Fact]
        public void PlusNeverHandsBackTheOriginal()
        {
            // Composing with nothing used to return `this`, which meant a caller holding
            // the result was holding the run's loadout. The fields are public and
            // mutable, so writing through it would bake a one-shot effect into the build
            // permanently.
            var loadout = new ItemModifiers { TurnsDelta = 2, InterestRateMul = 1.5 };
            ItemModifiers composed = loadout.Plus(null);

            Assert.NotSame(loadout, composed);
            Assert.Equal(loadout.TurnsDelta, composed.TurnsDelta);
            Assert.Equal(loadout.InterestRateMul, composed.InterestRateMul, 6);

            composed.TurnsDelta = 99;
            Assert.Equal(2, loadout.TurnsDelta);
        }

        [Fact]
        public void CopyIsIndependent()
        {
            var original = new ItemModifiers { WinLow = -2, WinHigh = 2, HandSizeDelta = 1 };
            ItemModifiers copy = original.Copy();

            copy.WinLow = -9;
            copy.HandSizeDelta = 7;

            Assert.Equal(-2, original.WinLow);
            Assert.Equal(1, original.HandSizeDelta);
            Assert.Equal(2, copy.WinHigh);   // untouched fields still carried over
        }

        [Fact]
        public void From_AggregatesTheWholeLibraryWithoutThrowing()
        {
            // Smoke test over the real 12-core library — catches a malformed entry.
            ItemModifiers all = ItemModifiers.From(ItemLibrary.All);
            Assert.NotNull(all);
            Assert.True(all.InterestRateMul > 0);
        }
    }
}
