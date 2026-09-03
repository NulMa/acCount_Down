using System.Collections.Generic;
using Xunit;

namespace AccountDown.Core.Tests
{
    /// <summary>
    /// Events are allowed to narrow the win band, which they express as a positive
    /// WinLow or a negative WinHigh. Composed against a build that never widened it,
    /// the raw sum inverts — high below low — and then nothing at all can win.
    ///
    /// That failure is quiet and expensive: the account is unwinnable, so the generator
    /// rejects every candidate it draws, exhausts its attempts, and ships one from the
    /// fallback anyway. The fairness gate reports nothing wrong.
    /// </summary>
    public class WinBandClampTests
    {
        [Fact]
        public void DefaultBandIsExactlyZero()
        {
            var m = new ItemModifiers();
            Assert.Equal(0, m.BandLow);
            Assert.Equal(0, m.BandHigh);
        }

        [Fact]
        public void WideningPassesThrough()
        {
            var m = new ItemModifiers { WinLow = -3, WinHigh = 2 };
            Assert.Equal(-3, m.BandLow);
            Assert.Equal(2, m.BandHigh);
        }

        [Fact]
        public void NarrowingPastZeroCannotInvertTheBand()
        {
            // What a narrowing event does to a build that never widened.
            var m = new ItemModifiers { WinLow = 1, WinHigh = -1 };
            Assert.Equal(0, m.BandLow);
            Assert.Equal(0, m.BandHigh);
            Assert.True(m.BandLow <= m.BandHigh);
        }

        [Fact]
        public void NarrowingEatsIntoAWidenedBandInstead()
        {
            // Laundry Machine widens to ±2; a narrowing event should take a step back off
            // that, not push through to nonsense.
            ItemModifiers build = ItemModifiers.From(new[] { ItemLibrary.LaundryMachine });
            ItemModifiers after = build.Plus(new ItemModifiers { WinLow = 1, WinHigh = -1 });

            Assert.Equal(-1, after.BandLow);
            Assert.Equal(1, after.BandHigh);
        }

        [Fact]
        public void ClampIsOrderIndependent()
        {
            // Clamping while composing would make these two disagree.
            var widenThenNarrow = new ItemModifiers { WinLow = -2, WinHigh = 2 }
                .Plus(new ItemModifiers { WinLow = 3, WinHigh = -3 });
            var narrowThenWiden = new ItemModifiers { WinLow = 3, WinHigh = -3 }
                .Plus(new ItemModifiers { WinLow = -2, WinHigh = 2 });

            Assert.Equal(widenThenNarrow.BandLow, narrowThenWiden.BandLow);
            Assert.Equal(widenThenNarrow.BandHigh, narrowThenWiden.BandHigh);
        }

        [Fact]
        public void ASessionUnderAnInvertedBandCanStillBeWon()
        {
            // The end-to-end version: land on exactly 0 with a narrowing event applied and
            // no band-widening core. Before the clamp this account was unwinnable.
            var narrowing = new ItemModifiers { WinLow = 2, WinHigh = -2 };
            var cfg = new AccountConfig(10, 0.0, 5, 2, new List<int> { 10, 4, 3 }, false);

            var g = new GameSession(cfg, null, narrowing);
            Assert.Equal(0, g.WinLow);
            Assert.Equal(0, g.WinHigh);

            g.PlayCard(0);
            Assert.Equal(GameStatus.Won, g.Status);
        }

        [Fact]
        public void EveryNarrowingEventStillLeavesGeneratableAccounts()
        {
            // Each event choice gets composed onto the run's loadout before generation.
            // Run the narrowing ones through the generator with a bare build — the case
            // that used to invert — and confirm the accounts come back solvable.
            foreach (EventDefinition e in EventLibrary.All)
            {
                foreach (EventChoice c in new[] { e.A, e.B })
                {
                    if (c.NextAccountMods == null) continue;
                    if (c.NextAccountMods.WinLow <= 0 && c.NextAccountMods.WinHigh >= 0) continue; // not narrowing

                    ItemModifiers mods = new ItemModifiers().Plus(c.NextAccountMods);
                    Assert.True(mods.BandLow <= mods.BandHigh, $"{c.Key} inverts the band");

                    for (int seed = 0; seed < 40; seed++)
                    {
                        AccountConfig cfg = AccountGenerator.Generate(
                            seed, 3, mods, c.BalanceMul, c.BalanceDelta);
                        Assert.NotNull(cfg);
                        Assert.True(AccountSolver.IsSolvable(cfg, mods),
                            $"{c.Key} seed {seed} produced an unsolvable account");
                    }
                }
            }
        }
    }

    public class EventLibraryTests
    {
        [Fact]
        public void EveryEventHasTwoDistinctlyKeyedChoices()
        {
            var seen = new HashSet<string>();
            foreach (EventDefinition e in EventLibrary.All)
            {
                Assert.False(string.IsNullOrEmpty(e.Id));
                Assert.True(seen.Add(e.Id), $"duplicate event id '{e.Id}'");
                Assert.NotNull(e.A);
                Assert.NotNull(e.B);
                Assert.Equal($"event.{e.Id}.a", e.A.Key);
                Assert.Equal($"event.{e.Id}.b", e.B.Key);
                Assert.Same(e, EventLibrary.ById(e.Id));
            }
        }

        [Fact]
        public void EveryChoiceIsSurvivable()
        {
            // No choice may make the next account ungeneratable, whatever it does to the
            // balance or the band. This is the promise that lets an event be a real
            // decision rather than a trap.
            foreach (EventDefinition e in EventLibrary.All)
            {
                foreach (EventChoice c in new[] { e.A, e.B })
                {
                    ItemModifiers mods = new ItemModifiers().Plus(c.NextAccountMods);
                    for (int tier = 0; tier <= 6; tier += 3)
                    {
                        AccountConfig cfg = AccountGenerator.Generate(
                            7000 + tier, tier, mods, c.BalanceMul, c.BalanceDelta);
                        Assert.NotNull(cfg);
                        Assert.True(AccountSolver.IsSolvable(cfg, mods),
                            $"{c.Key} at tier {tier} produced an unsolvable account");
                    }
                }
            }
        }

        [Fact]
        public void TheEventPoolGrewToNine()
        {
            Assert.Equal(9, EventLibrary.All.Length);
        }

        [Fact]
        public void PledgingACoreCostsExactlyOne()
        {
            var run = new RunManager(11, 3, 5);
            run.AddItem(ItemLibrary.Overdraft);
            run.AddItem(ItemLibrary.GracePeriod);

            run.ApplyEventChoice(EventLibrary.CollateralPledge.A);
            Assert.Single(run.Items);
        }

        [Fact]
        public void PledgingWithAnEmptyBuildIsHarmless()
        {
            // The choice stays available on an empty build — "I have nothing to put on
            // the table" is a legitimate way to take it — so it must not throw or go
            // negative.
            var run = new RunManager(12, 3, 5);
            run.ApplyEventChoice(EventLibrary.CollateralPledge.A);
            Assert.Empty(run.Items);
        }

        [Fact]
        public void PersistentInterestWeighsDownTheRestOfTheRun()
        {
            // Isolated from Guarantor's core grant, which moves the interest too — that
            // core is the payment, and testing them together would only measure the sum.
            var run = new RunManager(13, 3, 5);
            double before = run.Loadout.InterestRateMul;

            run.ApplyEventChoice(new EventChoice { Key = "test", PersistentInterestMul = 1.1 });
            double after = run.Loadout.InterestRateMul;
            Assert.Equal(before * 1.1, after, 6);

            // It stays for later accounts, unlike a one-shot NextAccountMods.
            run.Advance();
            run.Advance();
            Assert.Equal(after, run.Loadout.InterestRateMul, 6);
        }

        [Fact]
        public void GuarantorPaysACoreAndChargesInterestForIt()
        {
            var run = new RunManager(13, 3, 5);
            run.ApplyEventChoice(EventLibrary.Guarantor.A);

            Assert.Single(run.Items);

            // The rate is the granted core's own effect times the run-long weight.
            double coreOnly = ItemModifiers.From(run.Items).InterestRateMul;
            Assert.Equal(coreOnly * 1.1, run.Loadout.InterestRateMul, 6);
        }

        [Fact]
        public void PersistentInterestSurvivesASave()
        {
            var run = new RunManager(14, 3, 5);
            run.ApplyEventChoice(EventLibrary.Guarantor.A);
            run.Advance();

            RunManager restored = RunManager.FromSnapshot(run.Capture());
            Assert.Equal(run.Loadout.InterestRateMul, restored.Loadout.InterestRateMul, 6);

            // The loadout feeds generation, so losing it would rebuild the rest of the
            // run easier than the one the player agreed to.
            Assert.Equal(run.CurrentAccount().InitialBalance, restored.CurrentAccount().InitialBalance);
            Assert.Equal(run.CurrentAccount().DeckValues, restored.CurrentAccount().DeckValues);
        }

        [Fact]
        public void AnEventIsNotOfferedTwiceInARun()
        {
            var run = new RunManager(4242, 3, 5);
            var seen = new HashSet<string>();

            for (int node = 0; node < EventLibrary.All.Length; node++)
            {
                EventDefinition e = run.OfferEvent();
                Assert.True(seen.Add(e.Id), $"'{e.Id}' was offered twice");
                run.MarkEventSeen(e);
                for (int k = 0; k < 5; k++) run.Advance();
            }
        }

        [Fact]
        public void OfferEventStaysRepeatableUntilItIsTaken()
        {
            // Re-entering the node must show the same event, not consume a new one.
            var run = new RunManager(99, 3, 5);
            EventDefinition first = run.OfferEvent();
            Assert.Same(first, run.OfferEvent());
            Assert.Same(first, run.OfferEvent());
        }

        [Fact]
        public void SeenEventsSurviveASave()
        {
            var run = new RunManager(31, 3, 5);
            EventDefinition first = run.OfferEvent();
            run.MarkEventSeen(first);

            RunManager restored = RunManager.FromSnapshot(run.Capture());
            for (int k = 0; k < 5; k++) restored.Advance();
            Assert.NotEqual(first.Id, restored.OfferEvent().Id);
        }
    }
}
