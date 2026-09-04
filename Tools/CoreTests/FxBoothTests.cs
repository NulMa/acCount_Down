using System.Collections.Generic;
using Xunit;

namespace AccountDown.Core.Tests
{
    /// <summary>
    /// C-02 / Docs/무작위_효과_검증.md class A. The booth buys one number from outside
    /// the ledger each account. It is safe because the roll happens inside the
    /// generator's attempt loop — the deck the solver verifies is the deck that ships,
    /// rolled card and all.
    ///
    /// The design first had it adding to the *hand*, which had zero free slots and was
    /// pure upside anyway. In the deck it can also be dead weight, which is the risk the
    /// item was always meant to carry.
    /// </summary>
    public class FxBoothTests
    {
        private static RunManager WithBooth(int seed, int ascension = 0)
        {
            var run = new RunManager(seed, 3, 5, ascension);
            run.AddItem(ItemLibrary.FxBooth);
            return run;
        }

        [Fact]
        public void TheBoothIsJustOneExtraCard()
        {
            ItemDefinition b = ItemLibrary.FxBooth;
            Assert.Equal(1, b.DeckExtraCards);

            // And nothing else — the deck is the only thing it touches.
            Assert.Equal(0, b.WinLow);
            Assert.Equal(0, b.WinHigh);
            Assert.Equal(0, b.TurnsDelta);
            Assert.Equal(0, b.HandSizeDelta);
            Assert.Equal(1.0, b.InterestRateMul, 6);
            Assert.False(b.IsCoinFlip);
            Assert.False(b.ResolvesToRandomItem);
        }

        [Fact]
        public void ItReachesTheLoadoutTheGeneratorSees()
        {
            Assert.Equal(0, new RunManager(1, 3, 5, 0).Loadout.DeckExtraCards);
            Assert.Equal(1, WithBooth(1).Loadout.DeckExtraCards);
        }

        [Fact]
        public void TheDeckActuallyGrows()
        {
            for (int seed = 90; seed < 100; seed++)
            {
                var plain = new RunManager(seed, 3, 5, 0);
                var booth = WithBooth(seed);
                Assert.Equal(plain.CurrentAccount().DeckValues.Count + 1,
                             booth.CurrentAccount().DeckValues.Count);
            }
        }

        [Fact]
        public void TheForeignCardCanExceedTheNormalCardRange()
        {
            // A card drawn from the same range as every other card would just be an
            // eighth card. The spread is the point.
            int biggest = 0;
            for (int seed = 1; seed <= 120; seed++)
            {
                var run = WithBooth(seed);
                while (!run.RunComplete)
                {
                    foreach (int v in run.CurrentAccount().DeckValues)
                        if (v > biggest) biggest = v;
                    run.Advance();
                }
            }
            // Tier 0's ceiling is 12; a booth card can reach twice a tier ceiling.
            Assert.True(biggest > 22, $"largest card seen was {biggest}; the booth never rolled high");
        }

        [Fact]
        public void ItNeverAddsCardsToAHandSizeOrTurnCount()
        {
            // The reason it moved out of the hand: the scene has exactly five card slots
            // and the base hand plus every hand core already fills them.
            for (int seed = 300; seed < 310; seed++)
            {
                var plain = new RunManager(seed, 3, 5, 0);
                var booth = WithBooth(seed);
                Assert.Equal(plain.CurrentAccount().HandSize, booth.CurrentAccount().HandSize);
                Assert.Equal(plain.Loadout.HandSizeDelta, booth.Loadout.HandSizeDelta);
                Assert.Equal(plain.Loadout.TurnsDelta, booth.Loadout.TurnsDelta);
            }
        }

        [Fact]
        public void TheVerifiedDeckIsTheDeckThatShips()
        {
            // The trap this item was most likely to fall into: mixing the card in after
            // the solver has run would leave the fairness gate certifying a deck nobody
            // plays. Solving the account exactly as handed over is what rules that out.
            for (int seed = 400; seed < 425; seed++)
            {
                var run = WithBooth(seed);
                while (!run.RunComplete)
                {
                    AccountConfig cfg = run.CurrentAccount();
                    Assert.NotNull(cfg);
                    Assert.True(AccountSolver.IsSolvable(cfg, run.Loadout),
                        $"seed {seed}, account {run.AccountNumber} unsolvable with a foreign card");
                    run.Advance();
                }
            }
        }

        [Fact]
        public void TheSameSeedMixesTheSameCard()
        {
            List<int> Deck(int seed)
            {
                var run = WithBooth(seed);
                run.Advance();
                return new List<int>(run.CurrentAccount().DeckValues);
            }
            Assert.Equal(Deck(555), Deck(555));
        }

        [Fact]
        public void ABoothRunSurvivesASave()
        {
            var run = WithBooth(20260904);
            run.Advance();
            run.Advance();

            RunManager restored = RunManager.FromSnapshot(run.Capture());
            Assert.NotNull(restored);
            Assert.Equal(run.CurrentAccount().DeckValues, restored.CurrentAccount().DeckValues);
            Assert.Equal(1, restored.Loadout.DeckExtraCards);
        }

        [Fact]
        public void ItStacksWithStampsAndAscension()
        {
            // Both also rewrite the deck (EnsureStampTargets) or the loadout, and the
            // account still has to come out clearable.
            for (int level = 0; level <= Ascension.MaxLevel; level++)
            {
                var run = WithBooth(6100 + level, level);
                run.AddStamp(StampLibrary.Sqrt);
                run.AddStamp(StampLibrary.Negate);

                while (!run.RunComplete)
                {
                    AccountConfig cfg = run.CurrentAccount();
                    Assert.True(AccountSolver.IsSolvable(cfg, run.Loadout),
                        $"ascension {level}, account {run.AccountNumber} unsolvable");

                    // The stamp guarantee has to survive the extra card too.
                    bool sqrtTarget = false;
                    foreach (int v in cfg.DeckValues)
                        if (StampLibrary.Sqrt.CanApplyTo(v)) { sqrtTarget = true; break; }
                    Assert.True(sqrtTarget, $"ascension {level}: the root has nothing to press onto");

                    run.Advance();
                }
            }
        }

        [Fact]
        public void ZeroExtraCardsChangesNothing()
        {
            var mods = new ItemModifiers();
            Assert.Equal(0, mods.DeckExtraCards);
            Assert.Equal(0, mods.Copy().DeckExtraCards);
            Assert.Equal(0, mods.Plus(null).DeckExtraCards);

            // And a plain run's deck is untouched by the new generator step.
            var plain = new RunManager(31337, 3, 5, 0);
            Assert.Equal(7, plain.CurrentAccount().DeckValues.Count);
        }

        [Fact]
        public void ExtraCardsCompose()
        {
            var a = new ItemModifiers { DeckExtraCards = 1 };
            var b = new ItemModifiers { DeckExtraCards = 2 };
            Assert.Equal(3, a.Plus(b).DeckExtraCards);
            Assert.Equal(1, a.Copy().DeckExtraCards);
            Assert.Equal(1, ItemModifiers.From(new[] { ItemLibrary.FxBooth }).DeckExtraCards);
        }
    }
}
