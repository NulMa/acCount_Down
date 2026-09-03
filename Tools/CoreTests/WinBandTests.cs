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
        public void TheEventPoolGrewToSeven()
        {
            Assert.Equal(7, EventLibrary.All.Length);
        }
    }
}
