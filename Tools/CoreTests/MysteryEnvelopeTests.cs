using System.Collections.Generic;
using Xunit;

namespace AccountDown.Core.Tests
{
    /// <summary>
    /// C-02 / Docs/무작위_효과_검증.md. The envelope is the proof that the rule works:
    /// a roll that lands at an account boundary is verified by the same fairness gate as
    /// everything else, so the most random-looking item in the set needs no new engine.
    ///
    /// What has to stay true is that the roll never escapes that boundary — it must not
    /// reach the save, must not survive as an owned core, and must not change what the
    /// solver was asked about.
    /// </summary>
    public class MysteryEnvelopeTests
    {
        [Fact]
        public void TheEnvelopeIsNeverAThingYouOwn()
        {
            var run = new RunManager(4242, 3, 5, 0);
            run.AddItem(ItemLibrary.MysteryEnvelope);

            Assert.Single(run.Items);
            Assert.NotEqual(ItemLibrary.MysteryEnvelope.Id, run.Items[0].Id);
            Assert.False(run.Items[0].ResolvesToRandomItem);

            // It resolved into a real core, so ById can find it and a save can name it.
            Assert.NotNull(ItemLibrary.ById(run.Items[0].Id));
        }

        [Fact]
        public void ItIsNotInTheCorePool()
        {
            // All is what a mystery rolls *from*. Leaving the envelope out of it is what
            // stops one from resolving into another, and stops a save naming one.
            Assert.DoesNotContain(ItemLibrary.All, i => i.ResolvesToRandomItem);
            Assert.Contains(ItemLibrary.Offerable, i => i.ResolvesToRandomItem);
            Assert.Null(ItemLibrary.ById(ItemLibrary.MysteryEnvelope.Id));
        }

        [Fact]
        public void TheRollIsReproducibleFromTheSeed()
        {
            // The reason RunSnapshot needs no new field. Two runs of the same seed that
            // open the envelope at the same point must get the same core.
            string First(int seed)
            {
                var run = new RunManager(seed, 3, 5, 0);
                run.AddItem(ItemLibrary.MysteryEnvelope);
                return run.Items[0].Id;
            }

            Assert.Equal(First(99), First(99));
            Assert.Equal(First(12345), First(12345));
        }

        [Fact]
        public void DifferentSeedsDoNotAllRollTheSameCore()
        {
            // A "random" item that always produces Overdraft is a bug that would pass
            // every other test here.
            var seen = new HashSet<string>();
            for (int seed = 1; seed <= 60; seed++)
            {
                var run = new RunManager(seed, 3, 5, 0);
                run.AddItem(ItemLibrary.MysteryEnvelope);
                seen.Add(run.Items[0].Id);
            }
            Assert.True(seen.Count > 3, $"only {seen.Count} distinct cores over 60 seeds");
        }

        [Fact]
        public void ItNeverRollsSomethingAlreadyOwned()
        {
            var run = new RunManager(7, 3, 5, 0);
            run.AddItem(ItemLibrary.Overdraft);
            run.AddItem(ItemLibrary.LaundryMachine);
            run.AddItem(ItemLibrary.CreditLine);

            for (int i = 0; i < 5; i++)
            {
                int before = run.Items.Count;
                run.AddItem(ItemLibrary.MysteryEnvelope);

                // Every core in the build is distinct — a duplicate would stack its
                // modifiers twice and quietly double an interest multiplier.
                var ids = new HashSet<string>();
                foreach (ItemDefinition it in run.Items)
                    Assert.True(ids.Add(it.Id), $"duplicate core {it.Id}");
                Assert.Equal(before + 1, run.Items.Count);
            }
        }

        [Fact]
        public void AnExhaustedPoolResolvesToNothingRatherThanBreaking()
        {
            var run = new RunManager(3, 3, 5, 0);
            foreach (ItemDefinition it in ItemLibrary.All) run.AddItem(it);

            int owned = run.Items.Count;
            run.AddItem(ItemLibrary.MysteryEnvelope);
            Assert.Equal(owned, run.Items.Count);
        }

        [Fact]
        public void ItStopsBeingOfferedWhenThereIsNothingLeftToWin()
        {
            var run = new RunManager(11, 3, 5, 0);

            // With one core left the envelope is strictly worse than just taking it, and
            // with none it is a pick that does nothing. Neither belongs on the table.
            var all = new List<ItemDefinition>(ItemLibrary.All);
            for (int i = 0; i < all.Count - 1; i++) run.AddItem(all[i]);

            foreach (ItemDefinition it in run.OfferItems(3))
                Assert.False(it.ResolvesToRandomItem, "offered a gamble over a one-item pool");

            run.AddItem(all[all.Count - 1]);
            Assert.Empty(run.OfferItems(3));
        }

        [Fact]
        public void AResolvedRunSurvivesASave()
        {
            var run = new RunManager(2026, 3, 5, 0);
            run.AddItem(ItemLibrary.MysteryEnvelope);
            run.Advance();

            RunSnapshot snap = run.Capture();
            foreach (string id in snap.ItemIds)
                Assert.NotEqual(ItemLibrary.MysteryEnvelope.Id, id);

            RunManager restored = RunManager.FromSnapshot(snap);
            Assert.NotNull(restored);
            Assert.Equal(run.Items.Count, restored.Items.Count);
            Assert.Equal(run.Items[0].Id, restored.Items[0].Id);

            // And the account is the one it was before — the roll fed generation, so a
            // save that lost it would rebuild the rest of the run differently.
            Assert.Equal(run.CurrentAccount().InitialBalance, restored.CurrentAccount().InitialBalance);
            Assert.Equal(run.CurrentAccount().DeckValues, restored.CurrentAccount().DeckValues);
        }

        [Fact]
        public void EveryAccountAfterAGambleIsStillClearable()
        {
            // The whole point of the boundary rule. The roll resolves before generation,
            // so the fairness gate covers it like any deterministic core.
            for (int seed = 500; seed < 512; seed++)
            {
                var run = new RunManager(seed, 3, 5, 0);
                run.AddItem(ItemLibrary.MysteryEnvelope);

                while (!run.RunComplete)
                {
                    AccountConfig cfg = run.CurrentAccount();
                    Assert.NotNull(cfg);
                    Assert.True(AccountSolver.IsSolvable(cfg, run.Loadout),
                        $"seed {seed}, account {run.AccountNumber} unsolvable after a gamble");
                    if (run.AtAuditEnd) run.AddItem(ItemLibrary.MysteryEnvelope);
                    run.Advance();
                }
            }
        }

        [Fact]
        public void TheGambleCarriesNoModifiersOfItsOwn()
        {
            // If it ever did leak into a build, it must at least change nothing.
            ItemDefinition e = ItemLibrary.MysteryEnvelope;
            Assert.Equal(0, e.WinLow);
            Assert.Equal(0, e.WinHigh);
            Assert.Equal(0, e.TurnsDelta);
            Assert.Equal(0, e.HandSizeDelta);
            Assert.Equal(1.0, e.InterestRateMul, 6);
            Assert.Equal(0, e.LastTurnAutoDeduct);
        }
    }
}
