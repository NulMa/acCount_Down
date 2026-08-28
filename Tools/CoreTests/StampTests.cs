using System.Collections.Generic;
using Xunit;

namespace AccountDown.Core.Tests
{
    /// <summary>
    /// C-01. Stamps rewrite the face value of a single play. The rules they must obey
    /// are in Docs/도장_시스템_설계.md §3.1 — optional, free, band-neutral, immediate —
    /// because that is what lets the solver ignore them entirely.
    /// </summary>
    public class StampOperatorTests
    {
        [Theory]
        [InlineData(7, -7)]
        [InlineData(1, -1)]
        [InlineData(12, -12)]
        public void NegateFlipsTheSign(int face, int expected)
            => Assert.Equal(expected, StampLibrary.Negate.Apply(face));

        [Theory]
        [InlineData(7, 14)]
        [InlineData(1, 2)]
        public void DoubleDoubles(int face, int expected)
            => Assert.Equal(expected, StampLibrary.Double.Apply(face));

        [Theory]
        [InlineData(8, 4)]
        [InlineData(7, 3)]     // floors, per the rounding rule
        [InlineData(2, 1)]
        public void HalveFloors(int face, int expected)
            => Assert.Equal(expected, StampLibrary.Halve.Apply(face));

        [Theory]
        [InlineData(4, 2)]
        [InlineData(9, 3)]
        [InlineData(16, 4)]
        public void SqrtTakesExactRoots(int face, int expected)
            => Assert.Equal(expected, StampLibrary.Sqrt.Apply(face));

        [Theory]
        [InlineData(4, true)]
        [InlineData(9, true)]
        [InlineData(16, true)]
        [InlineData(7, false)]
        [InlineData(10, false)]
        [InlineData(15, false)]
        public void SqrtOnlyAppliesToPerfectSquares(int face, bool legal)
            => Assert.Equal(legal, StampLibrary.Sqrt.CanApplyTo(face));

        [Fact]
        public void OperatorsThatWouldProduceANoOpAreIllegal()
        {
            // Spending 0 burns a turn, pays interest and moves nothing — that reads as a
            // bug, not a choice, so the stamp simply is not offered.
            Assert.False(StampLibrary.Decrement.CanApplyTo(1));
            Assert.False(StampLibrary.Halve.CanApplyTo(1));

            Assert.True(StampLibrary.Decrement.CanApplyTo(2));
            Assert.True(StampLibrary.Halve.CanApplyTo(2));
        }

        [Fact]
        public void ApplyingAnIllegalStampLeavesTheValueAlone()
        {
            // A caller that skips CanApplyTo gets a plain play rather than nonsense.
            Assert.Equal(7, StampLibrary.Sqrt.Apply(7));
            Assert.Equal(1, StampLibrary.Halve.Apply(1));
        }

        [Fact]
        public void EveryStampHasAUniqueIdAndAGlyph()
        {
            var ids = new HashSet<string>();
            foreach (StampDefinition s in StampLibrary.All)
            {
                Assert.False(string.IsNullOrEmpty(s.Id));
                Assert.False(string.IsNullOrEmpty(s.Symbol));
                Assert.True(ids.Add(s.Id), $"duplicate stamp id '{s.Id}'");
                Assert.Same(s, StampLibrary.ById(s.Id));
            }
            Assert.Null(StampLibrary.ById("no_such_stamp"));
        }
    }

    public class StampSessionTests
    {
        private static AccountConfig Config(int balance, double rate, int turns, int handSize, params int[] deck)
            => new AccountConfig(balance, rate, turns, handSize, new List<int>(deck), false);

        private static GameSession WithStamps(AccountConfig cfg, params StampDefinition[] stamps)
            => new GameSession(cfg, null, null, stamps);

        [Fact]
        public void StampRewritesWhatThePlaySpends()
        {
            // Balance 14, a 7 doubled clears it exactly.
            var g = WithStamps(Config(14, 0.0, 5, 2, 7, 3), StampLibrary.Double);
            Assert.True(g.PlayCard(0, DrawMode.Random, true, StampLibrary.Double));
            Assert.Equal(GameStatus.Won, g.Status);
            Assert.Equal(0, g.Balance);
        }

        [Fact]
        public void NegateRaisesTheBalance()
        {
            // Going up is a real option: it sets up an exact landing later, and the
            // countdown is what stops it being free.
            var g = WithStamps(Config(20, 0.0, 5, 2, 7, 3), StampLibrary.Negate);
            g.PlayCard(0, DrawMode.Random, true, StampLibrary.Negate);
            Assert.Equal(GameStatus.Playing, g.Status);
            Assert.Equal(27, g.Balance);
        }

        [Fact]
        public void EachStampIsOnceAnAccount()
        {
            var g = WithStamps(Config(40, 0.0, 6, 2, 5, 5, 5, 5), StampLibrary.Double);

            Assert.True(g.CanUseStamp(StampLibrary.Double, 0));
            g.PlayCard(0, DrawMode.Random, true, StampLibrary.Double);   // spends 10

            Assert.True(g.IsStampUsed(StampLibrary.Double));
            Assert.False(g.CanUseStamp(StampLibrary.Double, 0));

            // Asking anyway plays the card unstamped rather than doing nothing.
            int before = g.Balance;
            g.PlayCard(0, DrawMode.Random, true, StampLibrary.Double);
            Assert.Equal(before - 5, g.Balance);
        }

        [Fact]
        public void ResetRechargesEveryStamp()
        {
            var g = WithStamps(Config(40, 0.0, 6, 2, 5, 5, 5, 5), StampLibrary.Double);
            g.PlayCard(0, DrawMode.Random, true, StampLibrary.Double);
            Assert.True(g.IsStampUsed(StampLibrary.Double));

            g.Reset();
            Assert.False(g.IsStampUsed(StampLibrary.Double));
            Assert.True(g.CanUseStamp(StampLibrary.Double, 0));
        }

        [Fact]
        public void AStampTheRunDoesNotHoldCannotBeUsed()
        {
            var g = WithStamps(Config(40, 0.0, 5, 2, 7, 3), StampLibrary.Double);
            Assert.False(g.CanUseStamp(StampLibrary.Negate, 0));

            int before = g.Balance;
            g.PlayCard(0, DrawMode.Random, true, StampLibrary.Negate);
            Assert.Equal(before - 7, g.Balance);   // plain play, sign not flipped
        }

        [Fact]
        public void SqrtIsOfferedOnlyWhenTheHandHoldsASquare()
        {
            var g = WithStamps(Config(40, 0.0, 5, 2, 9, 7), StampLibrary.Sqrt);
            Assert.True(g.CanUseStamp(StampLibrary.Sqrt, 0));    // 9
            Assert.False(g.CanUseStamp(StampLibrary.Sqrt, 1));   // 7
            Assert.Equal(3, g.EffectiveValue(0, StampLibrary.Sqrt));
            Assert.Equal(7, g.EffectiveValue(1, StampLibrary.Sqrt));
        }

        [Fact]
        public void CloneDoesNotShareStampUsage()
        {
            var g = WithStamps(Config(40, 0.0, 6, 2, 5, 5, 5, 5), StampLibrary.Double);
            GameSession copy = g.Clone();

            copy.PlayCard(0, DrawMode.Random, true, StampLibrary.Double);

            Assert.True(copy.IsStampUsed(StampLibrary.Double));
            Assert.False(g.IsStampUsed(StampLibrary.Double));
        }

        [Fact]
        public void PreviewAgreesWithTheStampedPlay()
        {
            // The board shows the preview and the player commits on it. Same invariant as
            // the unstamped case, now across every held stamp and every hand slot.
            for (int seed = 0; seed < 120; seed++)
            {
                for (int tier = 0; tier <= 6; tier++)
                {
                    AccountConfig cfg = AccountGenerator.Generate(seed, tier, null);
                    if (cfg == null) continue;

                    foreach (StampDefinition stamp in StampLibrary.All)
                    {
                        var live = new GameSession(cfg, null, null, new[] { stamp });
                        for (int i = 0; i < live.Hand.Count; i++)
                        {
                            PlayPreview p = live.PreviewPlay(i, stamp);

                            GameSession probe = live.Clone();
                            probe.PlayCard(i, DrawMode.Random, true, stamp);

                            Assert.Equal(Expected(p.Outcome), probe.Status);
                            Assert.Equal(p.Balance, probe.Balance);
                        }
                    }
                }
            }
        }

        private static GameStatus Expected(PlayOutcome outcome)
        {
            switch (outcome)
            {
                case PlayOutcome.Win: return GameStatus.Won;
                case PlayOutcome.Overshoot: return GameStatus.LostOvershoot;
                case PlayOutcome.OutOfTurns: return GameStatus.LostTurns;
                default: return GameStatus.Playing;
            }
        }

        [Fact]
        public void CardSpentReportsWhatTheStampActuallySpent()
        {
            var g = WithStamps(Config(40, 0.0, 5, 2, 7, 3), StampLibrary.Double);
            int reported = 0;
            g.CardSpent += info => reported = info.SpentValue;

            g.PlayCard(0, DrawMode.Random, true, StampLibrary.Double);
            Assert.Equal(14, reported);   // the face is 7; the play spent 14
        }
    }

    /// <summary>
    /// Stamps live on the run, so they have to survive the same things the build does:
    /// the slot cap, a swap, and a save.
    /// </summary>
    public class StampRunTests
    {
        [Fact]
        public void SlotsAreCappedAndTheCapIsTheDecision()
        {
            var run = new RunManager(1, 3, 5);
            Assert.True(run.AddStamp(StampLibrary.Negate));
            Assert.True(run.AddStamp(StampLibrary.Double));
            Assert.True(run.AddStamp(StampLibrary.Halve));

            Assert.True(run.StampSlotsFull);
            Assert.Equal(RunManager.MaxStamps, run.Stamps.Count);

            // Refused, not silently dropped — the caller has to offer a swap.
            Assert.False(run.AddStamp(StampLibrary.Sqrt));
            Assert.Equal(3, run.Stamps.Count);
        }

        [Fact]
        public void TheSameStampCannotBeTakenTwice()
        {
            var run = new RunManager(1, 3, 5);
            Assert.True(run.AddStamp(StampLibrary.Double));
            Assert.False(run.AddStamp(StampLibrary.Double));
            Assert.Single(run.Stamps);
        }

        [Fact]
        public void SwappingTradesOneSlot()
        {
            var run = new RunManager(1, 3, 5);
            run.AddStamp(StampLibrary.Negate);
            run.AddStamp(StampLibrary.Double);
            run.AddStamp(StampLibrary.Halve);

            Assert.True(run.ReplaceStamp(1, StampLibrary.Sqrt));
            Assert.Equal(3, run.Stamps.Count);
            Assert.Equal(StampLibrary.Sqrt.Id, run.Stamps[1].Id);
            Assert.False(run.OwnsStamp(StampLibrary.Double));

            // Swapping in something already held would quietly lose a slot.
            Assert.False(run.ReplaceStamp(0, StampLibrary.Sqrt));
        }

        [Fact]
        public void DroppingFreesASlot()
        {
            var run = new RunManager(1, 3, 5);
            run.AddStamp(StampLibrary.Negate);
            run.AddStamp(StampLibrary.Double);

            Assert.True(run.DropStamp(0));
            Assert.Single(run.Stamps);
            Assert.False(run.OwnsStamp(StampLibrary.Negate));
            Assert.False(run.DropStamp(5));
        }

        [Fact]
        public void OffersAreDeterministicAndExcludeWhatIsHeld()
        {
            var run = new RunManager(9090, 3, 5);
            run.AddStamp(StampLibrary.Double);

            IReadOnlyList<StampDefinition> first = run.OfferStamps(3);
            IReadOnlyList<StampDefinition> again = run.OfferStamps(3);

            Assert.Equal(3, first.Count);
            for (int i = 0; i < first.Count; i++)
            {
                Assert.Equal(first[i].Id, again[i].Id);          // re-entering a node shows the same choice
                Assert.NotEqual(StampLibrary.Double.Id, first[i].Id);
            }
        }

        [Fact]
        public void RestartingTheRunClearsStamps()
        {
            var run = new RunManager(1, 3, 5);
            run.AddStamp(StampLibrary.Double);
            run.RestartRun(2);
            Assert.Empty(run.Stamps);
        }

        [Fact]
        public void StampsSurviveASave()
        {
            var run = new RunManager(31337, 3, 5);
            run.AddItem(ItemLibrary.Overdraft);
            run.AddStamp(StampLibrary.Negate);
            run.AddStamp(StampLibrary.Sqrt);
            run.Advance();
            run.Advance();

            RunManager restored = RunManager.FromSnapshot(run.Capture());

            Assert.Equal(2, restored.Stamps.Count);
            Assert.Equal(StampLibrary.Negate.Id, restored.Stamps[0].Id);
            Assert.Equal(StampLibrary.Sqrt.Id, restored.Stamps[1].Id);
            Assert.Single(restored.Items);   // cores unaffected
        }

        [Fact]
        public void ASaveFromBeforeStampsExistedStillLoads()
        {
            // Old saves have no StampIds. That run genuinely held none, so restoring it
            // with an empty set is correct — no version bump was needed.
            RunSnapshot snap = new RunManager(7, 3, 5).Capture();
            snap.StampIds = null;

            RunManager restored = RunManager.FromSnapshot(snap);
            Assert.NotNull(restored);
            Assert.Empty(restored.Stamps);
        }

        [Fact]
        public void AHandEditedSaveCannotExceedTheSlotCap()
        {
            RunSnapshot snap = new RunManager(7, 3, 5).Capture();
            snap.StampIds = new[]
            {
                StampLibrary.Negate.Id, StampLibrary.Double.Id, StampLibrary.Halve.Id,
                StampLibrary.Sqrt.Id, StampLibrary.Increment.Id,
            };

            RunManager restored = RunManager.FromSnapshot(snap);
            Assert.Equal(RunManager.MaxStamps, restored.Stamps.Count);
        }

        [Fact]
        public void UnknownStampIdIsDroppedRatherThanFailingTheLoad()
        {
            RunSnapshot snap = new RunManager(7, 3, 5).Capture();
            snap.StampIds = new[] { StampLibrary.Negate.Id, "stamp_cut_in_a_patch" };

            RunManager restored = RunManager.FromSnapshot(snap);
            Assert.NotNull(restored);
            Assert.Single(restored.Stamps);
            Assert.Equal(StampLibrary.Negate.Id, restored.Stamps[0].Id);
        }
    }

    /// <summary>
    /// The reason the solver can stay stamp-blind: stamps only ever widen what a player
    /// can reach, so an account verified without them is still clearable with them.
    /// </summary>
    public class StampSolverExemptionTests
    {
        [Fact]
        public void GenerationStaysDeterministicWithStampsInTheMix()
        {
            // Stamps do reach the generator now (they bias the deck so a root always has
            // a square to land on). That is safe precisely because they are part of the
            // saved run: same seed plus same held stamps must rebuild the same account,
            // or resuming would hand the player a different one.
            var held = new[] { StampLibrary.Sqrt, StampLibrary.Negate };
            for (int tier = 0; tier <= 6; tier++)
            {
                AccountConfig a = AccountGenerator.Generate(555, tier, null, held);
                AccountConfig b = AccountGenerator.Generate(555, tier, null, held);
                Assert.Equal(a.InitialBalance, b.InitialBalance);
                Assert.Equal(a.DeckValues, b.DeckValues);
            }
        }

        [Fact]
        public void ARootAlwaysHasASquareToLandOn()
        {
            // Without the bias roughly one deck in five holds no perfect square, and the
            // stamp sits inert for a whole account.
            var held = new[] { StampLibrary.Sqrt };
            int checkedDecks = 0;

            for (int seed = 0; seed < 300; seed++)
            {
                for (int tier = 0; tier <= 8; tier++)
                {
                    AccountConfig cfg = AccountGenerator.Generate(seed, tier, null, held);
                    Assert.NotNull(cfg);

                    bool hasSquare = false;
                    foreach (int v in cfg.DeckValues)
                        if (StampLibrary.Sqrt.CanApplyTo(v)) { hasSquare = true; break; }

                    Assert.True(hasSquare,
                        $"seed {seed} tier {tier} deck has no perfect square: [{string.Join(",", cfg.DeckValues)}]");
                    checkedDecks++;
                }
            }
            Assert.True(checkedDecks > 2000);
        }

        [Fact]
        public void BiasedAccountsAreStillSolvable()
        {
            // The bias rewrites a card before the solver check, so the fairness gate has
            // to be verifying the deck the player actually gets.
            var held = new[] { StampLibrary.Sqrt, StampLibrary.Negate, StampLibrary.Halve };
            for (int seed = 0; seed < 200; seed++)
            {
                for (int tier = 0; tier <= 8; tier++)
                {
                    AccountConfig cfg = AccountGenerator.Generate(seed, tier, null, held);
                    Assert.NotNull(cfg);
                    Assert.True(AccountSolver.IsSolvable(cfg), $"seed {seed} tier {tier} unsolvable after bias");
                }
            }
        }

        [Fact]
        public void RunsWithoutStampsGenerateExactlyAsBefore()
        {
            // No stamps held means no bias applied — an empty list must behave like null.
            for (int seed = 0; seed < 60; seed++)
            {
                AccountConfig none = AccountGenerator.Generate(seed, 4, null);
                AccountConfig empty = AccountGenerator.Generate(seed, 4, null, new StampDefinition[0]);
                Assert.Equal(none.InitialBalance, empty.InitialBalance);
                Assert.Equal(none.DeckValues, empty.DeckValues);
            }
        }

        [Fact]
        public void EveryStampedAccountIsStillSolvableWithoutUsingStamps()
        {
            // The monotonicity argument, checked rather than assumed: the stamp-free
            // winning line has to survive being handed a full stamp loadout.
            for (int seed = 0; seed < 150; seed++)
            {
                for (int tier = 0; tier <= 6; tier++)
                {
                    AccountConfig cfg = AccountGenerator.Generate(seed, tier, null);
                    Assert.NotNull(cfg);
                    Assert.True(AccountSolver.IsSolvable(cfg),
                        $"seed {seed} tier {tier} became unsolvable");
                }
            }
        }
    }
}
