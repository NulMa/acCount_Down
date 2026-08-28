using Xunit;

namespace AccountDown.Core.Tests
{
    /// <summary>
    /// T-01 save/resume. The contract that matters is not "the fields came back" but
    /// "the restored run plays the same": same seed, same index and same build have to
    /// regenerate byte-identical accounts, or a resumed run is a different run.
    /// </summary>
    public class RunSnapshotTests
    {
        private static RunManager BuildRunInProgress()
        {
            var run = new RunManager(20260827, 3, 5);
            run.AddItem(ItemLibrary.Overdraft);
            run.AddItem(ItemLibrary.FastHands);
            run.Advance();
            run.Advance();
            run.Advance();
            return run;
        }

        [Fact]
        public void RoundTrip_PreservesRunPosition()
        {
            RunManager original = BuildRunInProgress();
            RunManager restored = RunManager.FromSnapshot(original.Capture());

            Assert.NotNull(restored);
            Assert.Equal(original.MasterSeed, restored.MasterSeed);
            Assert.Equal(original.AccountIndex, restored.AccountIndex);
            Assert.Equal(original.AccountsPerRun, restored.AccountsPerRun);
            Assert.Equal(original.AccountsPerAudit, restored.AccountsPerAudit);
            Assert.Equal(original.CurrentAudit, restored.CurrentAudit);
        }

        [Fact]
        public void RoundTrip_PreservesTheBuild()
        {
            RunManager restored = RunManager.FromSnapshot(BuildRunInProgress().Capture());

            Assert.Equal(2, restored.Items.Count);
            Assert.Equal(ItemLibrary.Overdraft.Id, restored.Items[0].Id);
            Assert.Equal(ItemLibrary.FastHands.Id, restored.Items[1].Id);

            // Same items must aggregate to the same rule changes, not just the same ids.
            ItemModifiers expected = ItemModifiers.From(BuildRunInProgress().Items);
            ItemModifiers actual = restored.Loadout;
            Assert.Equal(expected.WinLow, actual.WinLow);
            Assert.Equal(expected.WinHigh, actual.WinHigh);
            Assert.Equal(expected.HandSizeDelta, actual.HandSizeDelta);
            Assert.Equal(expected.TurnsDelta, actual.TurnsDelta);
            Assert.Equal(expected.InterestRateMul, actual.InterestRateMul, 6);
            Assert.Equal(expected.LastTurnAutoDeduct, actual.LastTurnAutoDeduct);
        }

        [Fact]
        public void RestoredRun_RegeneratesTheIdenticalAccount()
        {
            // The whole point: resume must not silently hand the player a different
            // account than the one they were on.
            RunManager original = BuildRunInProgress();
            AccountConfig before = original.CurrentAccount();

            AccountConfig after = RunManager.FromSnapshot(original.Capture()).CurrentAccount();

            Assert.Equal(before.InitialBalance, after.InitialBalance);
            Assert.Equal(before.Turns, after.Turns);
            Assert.Equal(before.HandSize, after.HandSize);
            Assert.Equal(before.InterestRate, after.InterestRate);
            Assert.Equal(before.DeckValues, after.DeckValues);
        }

        [Fact]
        public void RestoredRun_RegeneratesEveryRemainingAccount()
        {
            RunManager original = BuildRunInProgress();
            RunManager restored = RunManager.FromSnapshot(original.Capture());

            while (!original.RunComplete)
            {
                AccountConfig a = original.CurrentAccount();
                AccountConfig b = restored.CurrentAccount();
                Assert.Equal(a.InitialBalance, b.InitialBalance);
                Assert.Equal(a.DeckValues, b.DeckValues);
                original.Advance();
                restored.Advance();
            }
            Assert.True(restored.RunComplete);
        }

        [Fact]
        public void RestoredRun_RegeneratesEveryRemainingAccount_WithStampsHeld()
        {
            // Deck generation now biases itself around the stamps the run carries, so the
            // save has to carry them too. If it did not, resuming would rebuild different
            // decks from the same seed — the exact failure the snapshot exists to prevent.
            var original = new RunManager(6060, 3, 5);
            original.AddItem(ItemLibrary.CreditLine);
            original.AddStamp(StampLibrary.Sqrt);
            original.AddStamp(StampLibrary.Negate);
            original.Advance();
            original.Advance();

            RunManager restored = RunManager.FromSnapshot(original.Capture());
            Assert.NotNull(restored);

            while (!original.RunComplete)
            {
                AccountConfig a = original.CurrentAccount();
                AccountConfig b = restored.CurrentAccount();
                Assert.Equal(a.InitialBalance, b.InitialBalance);
                Assert.Equal(a.Turns, b.Turns);
                Assert.Equal(a.DeckValues, b.DeckValues);
                original.Advance();
                restored.Advance();
            }
            Assert.True(restored.RunComplete);
        }

        [Fact]
        public void RoundTrip_PreservesAQueuedEventEffect()
        {
            var run = new RunManager(999, 3, 5);
            run.ApplyEventChoice(new EventChoice
            {
                BalanceMul = 1.25,
                BalanceDelta = 3,
                NextAccountMods = new ItemModifiers { TurnsDelta = 1, InterestRateMul = 1.5 },
            });
            run.Advance();

            // The queued effect lands on the account the player is about to face, so it
            // has to survive a save taken between the event and that account.
            AccountConfig before = run.CurrentAccount();
            AccountConfig after = RunManager.FromSnapshot(run.Capture()).CurrentAccount();

            Assert.Equal(before.InitialBalance, after.InitialBalance);
            Assert.Equal(before.Turns, after.Turns);
            Assert.Equal(before.DeckValues, after.DeckValues);
        }

        [Fact]
        public void RunWithNoQueuedEvent_RoundTripsWithoutInventingOne()
        {
            RunSnapshot snap = new RunManager(7, 3, 5).Capture();
            Assert.False(snap.HasPendingMods);
            Assert.Equal(-1, snap.PendingForIndex);
            Assert.NotNull(RunManager.FromSnapshot(snap));
        }

        // ---- Rejecting saves that should not be trusted ----

        [Fact]
        public void NullSnapshot_RestoresToNothing()
        {
            Assert.Null(RunManager.FromSnapshot(null));
        }

        [Fact]
        public void SnapshotFromAnOlderVersion_IsRejected()
        {
            RunSnapshot snap = BuildRunInProgress().Capture();
            snap.Version = RunSnapshot.CurrentVersion - 1;
            Assert.False(snap.IsValid());
            Assert.Null(RunManager.FromSnapshot(snap));
        }

        [Theory]
        [InlineData(-1)]      // negative index
        [InlineData(16)]      // past the end of a 3x5 run
        public void SnapshotWithAnImpossibleIndex_IsRejected(int index)
        {
            RunSnapshot snap = BuildRunInProgress().Capture();
            snap.AccountIndex = index;
            Assert.False(snap.IsValid());
            Assert.Null(RunManager.FromSnapshot(snap));
        }

        [Fact]
        public void SnapshotWithAZeroedInterestMultiplier_IsRejected()
        {
            // A default-constructed / zero-filled blob would otherwise restore a run
            // whose interest multiplier is 0, quietly disabling interest for the rest
            // of the game.
            RunSnapshot snap = BuildRunInProgress().Capture();
            snap.PendingInterestRateMul = 0.0;
            Assert.False(snap.IsValid());
        }

        [Fact]
        public void UnknownItemId_IsDroppedRatherThanFailingTheLoad()
        {
            // A core removed in a patch must not brick an existing save.
            RunSnapshot snap = BuildRunInProgress().Capture();
            snap.ItemIds = new[] { ItemLibrary.Overdraft.Id, "core_that_was_removed" };

            RunManager restored = RunManager.FromSnapshot(snap);
            Assert.NotNull(restored);
            Assert.Single(restored.Items);
            Assert.Equal(ItemLibrary.Overdraft.Id, restored.Items[0].Id);
        }

        [Fact]
        public void CompletedRun_IsAValidSnapshot()
        {
            // AccountIndex == AccountsPerRun is the legitimate "run finished" state.
            var run = new RunManager(1, 3, 5);
            while (!run.RunComplete) run.Advance();

            RunSnapshot snap = run.Capture();
            Assert.True(snap.IsValid());
            Assert.True(RunManager.FromSnapshot(snap).RunComplete);
        }
    }
}
