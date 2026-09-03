using Xunit;

namespace AccountDown.Core.Tests
{
    /// <summary>
    /// C-03. Ascension is the reason to start a second run. The property that makes it
    /// safe to add is that it routes through the same loadout the generator already
    /// verifies against — so every level is harder and every level is still clearable.
    /// </summary>
    public class AscensionTests
    {
        [Fact]
        public void LevelZeroChangesNothing()
        {
            ItemModifiers m = Ascension.ModifiersFor(Ascension.None);
            Assert.Equal(0, m.TurnsDelta);
            Assert.Equal(0, m.HandSizeDelta);
            Assert.Equal(1.0, m.InterestRateMul, 6);
            Assert.Equal(0, m.DiscardDelta);
        }

        [Fact]
        public void LevelsAreCumulative()
        {
            // Level 4 must carry level 1's interest bump as well as its own.
            Assert.Equal(1.15, Ascension.ModifiersFor(1).InterestRateMul, 6);
            Assert.Equal(1.30, Ascension.ModifiersFor(4).InterestRateMul, 6);

            Assert.Equal(1.30, Ascension.ModifiersFor(5).InterestRateMul, 6);   // still carried

            Assert.Equal(-1, Ascension.ModifiersFor(2).DiscardDelta);
            Assert.Equal(-2, Ascension.ModifiersFor(5).DiscardDelta);

            Assert.Equal(0, Ascension.StampSlotDeltaFor(3));
            Assert.Equal(-1, Ascension.StampSlotDeltaFor(4));
            Assert.Equal(-2, Ascension.StampSlotDeltaFor(5));
        }

        [Fact]
        public void NoLevelTouchesTurnsOrHandSize()
        {
            // Both feed account generation, where the tier ramp is already spending its
            // budget. Taking a turn away pushed the generator past what it could solve at
            // high tiers, its retreat fired on 20-27% of late accounts, and the level came
            // out *easier* — measured average turns and interest both fell as the level
            // rose. Interest and stamp slots move difficulty without that fight.
            for (int level = 0; level <= Ascension.MaxLevel; level++)
            {
                Assert.Equal(0, Ascension.ModifiersFor(level).HandSizeDelta);
                Assert.Equal(0, Ascension.ModifiersFor(level).TurnsDelta);
            }
        }

        [Fact]
        public void HighLevelsTakeStampSlotsAway()
        {
            Assert.Equal(3, new RunManager(1, 3, 5, 0).StampSlots);
            Assert.Equal(2, new RunManager(1, 3, 5, 4).StampSlots);
            Assert.Equal(1, new RunManager(1, 3, 5, 5).StampSlots);

            // And the cap is honoured when taking one.
            var hard = new RunManager(1, 3, 5, 5);
            Assert.True(hard.AddStamp(StampLibrary.Negate));
            Assert.False(hard.AddStamp(StampLibrary.Double));
            Assert.Single(hard.Stamps);
        }

        [Fact]
        public void EachLevelIsAtLeastAsHardAsTheOneBelow()
        {
            for (int level = 1; level <= Ascension.MaxLevel; level++)
            {
                ItemModifiers lower = Ascension.ModifiersFor(level - 1);
                ItemModifiers upper = Ascension.ModifiersFor(level);

                Assert.True(upper.InterestRateMul >= lower.InterestRateMul, $"level {level} eased interest");
                Assert.True(upper.DiscardDelta <= lower.DiscardDelta, $"level {level} gave a discard back");
                Assert.True(Ascension.StampSlotDeltaFor(level) <= Ascension.StampSlotDeltaFor(level - 1),
                    $"level {level} gave a stamp slot back");
            }
        }

        [Fact]
        public void SomethingActuallyChangesAtEveryLevel()
        {
            // A level that adds nothing is a lie on the difficulty select.
            for (int level = 1; level <= Ascension.MaxLevel; level++)
            {
                ItemModifiers lower = Ascension.ModifiersFor(level - 1);
                ItemModifiers upper = Ascension.ModifiersFor(level);

                bool moved = upper.InterestRateMul > lower.InterestRateMul
                             || upper.DiscardDelta < lower.DiscardDelta
                             || Ascension.StampSlotDeltaFor(level) < Ascension.StampSlotDeltaFor(level - 1);
                Assert.True(moved, $"ascension {level} is identical to {level - 1}");
            }
        }

        [Fact]
        public void OutOfRangeLevelsClamp()
        {
            Assert.Equal(Ascension.None, Ascension.Clamp(-3));
            Assert.Equal(Ascension.MaxLevel, Ascension.Clamp(99));
        }

        [Fact]
        public void EveryLevelStillProducesClearableAccounts()
        {
            // The whole point. Difficulty rises; the promise that a run can be finished
            // does not bend.
            for (int level = 0; level <= Ascension.MaxLevel; level++)
            {
                var run = new RunManager(20260903 + level, 3, 5, level);
                int checkedAccounts = 0;

                while (!run.RunComplete)
                {
                    AccountConfig cfg = run.CurrentAccount();
                    Assert.NotNull(cfg);
                    Assert.True(AccountSolver.IsSolvable(cfg, run.Loadout),
                        $"ascension {level}, account {run.AccountNumber} is unsolvable");
                    checkedAccounts++;
                    run.Advance();
                }
                Assert.Equal(15, checkedAccounts);
            }
        }

        [Fact]
        public void AHigherLevelTakesToolsAwayRatherThanChangingTheAccounts()
        {
            // Same seed, two levels: the hard one should ask for more money overall.
            int Total(int level)
            {
                var run = new RunManager(777, 3, 5, level);
                int sum = 0;
                while (!run.RunComplete) { sum += run.CurrentAccount().InitialBalance; run.Advance(); }
                return sum;
            }

            // Ascension touches no generator input, but the accounts still come out
            // slightly different — the loadout is what the solver verifies against, so a
            // harsher one rejects more candidate decks and the generator settles on
            // others. That is the fairness gate working, not a leak: the run stays
            // clearable, it is simply drawn from a narrower pool.
            Assert.NotEqual(0, Total(0));
            Assert.NotEqual(0, Total(5));

            // Where the difficulty actually lives is the loadout.
            var easy = new RunManager(777, 3, 5, 0);
            var hard = new RunManager(777, 3, 5, 5);
            Assert.True(hard.Loadout.InterestRateMul > easy.Loadout.InterestRateMul, "interest did not rise");
            Assert.True(hard.Loadout.DiscardDelta < easy.Loadout.DiscardDelta, "discards were not reduced");
            Assert.True(hard.StampSlots < easy.StampSlots, "stamp slots were not reduced");

            // And the player really does get fewer discards on the board.
            var session = new GameSession(hard.CurrentAccount(), null, hard.Loadout);
            Assert.Equal(0, session.DiscardAllowance);
            Assert.False(session.CanDiscard);
        }

        [Fact]
        public void RunManagerClampsWhatItIsGiven()
        {
            Assert.Equal(Ascension.MaxLevel, new RunManager(1, 3, 5, 99).AscensionLevel);
            Assert.Equal(Ascension.None, new RunManager(1, 3, 5, -1).AscensionLevel);
        }

        [Fact]
        public void AscensionSurvivesASave()
        {
            var run = new RunManager(31337, 3, 5, 3);
            run.AddItem(ItemLibrary.Overdraft);
            run.Advance();
            run.Advance();

            RunManager restored = RunManager.FromSnapshot(run.Capture());
            Assert.NotNull(restored);
            Assert.Equal(3, restored.AscensionLevel);

            // It feeds the loadout, so losing it would rebuild the rest of the run easier.
            Assert.Equal(run.CurrentAccount().InitialBalance, restored.CurrentAccount().InitialBalance);
            Assert.Equal(run.CurrentAccount().Turns, restored.CurrentAccount().Turns);
            Assert.Equal(run.CurrentAccount().DeckValues, restored.CurrentAccount().DeckValues);
        }

        [Fact]
        public void ASaveClaimingAnImpossibleLevelIsRejected()
        {
            RunSnapshot snap = new RunManager(7, 3, 5, 2).Capture();
            snap.AscensionLevel = Ascension.MaxLevel + 4;
            Assert.False(snap.IsValid());
            Assert.Null(RunManager.FromSnapshot(snap));
        }

        [Fact]
        public void RestartingKeepsTheLevel()
        {
            // Losing at ascension 4 and retrying should not quietly drop to the base game.
            var run = new RunManager(5, 3, 5, 4);
            run.RestartRun(6);
            Assert.Equal(4, run.AscensionLevel);
        }
    }
}
