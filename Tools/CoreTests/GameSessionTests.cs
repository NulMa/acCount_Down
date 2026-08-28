using System.Collections.Generic;
using Xunit;

namespace AccountDown.Core.Tests
{
    /// <summary>
    /// Rules that are easy to break and expensive to notice: the interest rounding,
    /// the win band, the order of auto-deduct vs. landing check, and the
    /// preview/play agreement that GameSession.cs:158-163 claims to guarantee.
    /// </summary>
    public class GameSessionTests
    {
        private static AccountConfig Config(
            int balance, double rate, int turns, int handSize, params int[] deck)
            => new AccountConfig(balance, rate, turns, handSize, new List<int>(deck), false);

        // ---- Landing / win band ----

        [Fact]
        public void LandingExactlyZero_Wins()
        {
            var g = new GameSession(Config(10, 0.0, 5, 2, 10, 4, 3));
            Assert.True(g.PlayCard(0));           // the opening hand is the first HandSize cards
            Assert.Equal(GameStatus.Won, g.Status);
            Assert.Equal(0, g.Balance);
        }

        [Fact]
        public void OvershootingBelowZero_Loses()
        {
            var g = new GameSession(Config(5, 0.0, 5, 2, 9, 4, 3));
            Assert.True(g.PlayCard(0));
            Assert.Equal(GameStatus.LostOvershoot, g.Status);
            Assert.True(g.Balance < 0);
        }

        [Fact]
        public void DefaultWinBand_IsExactlyZero()
        {
            var g = new GameSession(Config(10, 0.0, 5, 2, 10, 4));
            Assert.Equal(0, g.WinLow);
            Assert.Equal(0, g.WinHigh);
        }

        [Fact]
        public void WidenedWinBand_AcceptsNearMiss()
        {
            // A core that widens the band downward turns an overshoot into a win.
            var mods = new ItemModifiers { WinLow = -2, WinHigh = 0 };
            var g = new GameSession(Config(10, 0.0, 5, 2, 11, 4), null, mods);
            Assert.True(g.PlayCard(0));
            Assert.Equal(GameStatus.Won, g.Status);
            Assert.Equal(-1, g.Balance);
        }

        // ---- Interest ----

        [Fact]
        public void Interest_IsCeilRounded_NotTruncated()
        {
            // 20 - 4 = 16, interest = ceil(16 * 0.1) = ceil(1.6) = 2  (not 1)
            var g = new GameSession(Config(20, 0.10, 5, 2, 4, 3, 7));
            g.PlayCard(0);
            Assert.Equal(GameStatus.Playing, g.Status);
            Assert.Equal(18, g.Balance);
        }

        [Fact]
        public void Interest_IsSkipped_WhenTheCardWins()
        {
            // Landing check runs before interest, so a winning card never pays it.
            var g = new GameSession(Config(10, 0.50, 5, 2, 10, 4));
            g.PlayCard(0);
            Assert.Equal(GameStatus.Won, g.Status);
            Assert.Equal(0, g.Balance);
        }

        [Fact]
        public void ProjectedInterest_MatchesWhatTheTurnActuallyCharges()
        {
            var g = new GameSession(Config(30, 0.10, 5, 2, 5, 4, 6));
            int balanceAfterCard = g.Balance - g.Hand[0].Value;
            var probe = new GameSession(Config(balanceAfterCard, 0.10, 5, 2, 5, 4, 6));
            int expected = probe.ProjectedInterest;

            g.PlayCard(0);
            Assert.Equal(balanceAfterCard + expected, g.Balance);
        }

        // ---- Auto-deduct ordering (Standing Order style cores) ----

        [Fact]
        public void LastTurnAutoDeduct_AppliesBeforeLandingCheck()
        {
            // Balance 10, play 7, forced -3 on the final turn => exactly 0 => win.
            var mods = new ItemModifiers { LastTurnAutoDeduct = 3 };
            var g = new GameSession(Config(10, 0.0, 1, 2, 7, 4), null, mods);
            Assert.True(g.PlayCard(0));
            Assert.Equal(GameStatus.Won, g.Status);
            Assert.Equal(0, g.Balance);
        }

        [Fact]
        public void LastTurnAutoDeduct_DoesNotFireOnEarlierTurns()
        {
            var mods = new ItemModifiers { LastTurnAutoDeduct = 3 };
            var g = new GameSession(Config(20, 0.0, 3, 2, 7, 4, 5), null, mods);
            g.PlayCard(0);
            Assert.Equal(GameStatus.Playing, g.Status);
            Assert.Equal(13, g.Balance);   // 20 - 7, no forced deduction yet
        }

        // ---- Turn countdown ----

        [Fact]
        public void RunningOutOfTurns_LosesByTurns_NotOvershoot()
        {
            var g = new GameSession(Config(50, 0.0, 1, 2, 2, 3, 4));
            g.PlayCard(0);
            Assert.Equal(GameStatus.LostTurns, g.Status);
        }

        [Fact]
        public void TurnsDelta_ExtendsTheCountdown()
        {
            var baseline = new GameSession(Config(50, 0.0, 5, 2, 2, 3));
            var extended = new GameSession(Config(50, 0.0, 5, 2, 2, 3), null,
                new ItemModifiers { TurnsDelta = 2 });
            Assert.Equal(baseline.TurnsLeft + 2, extended.TurnsLeft);
        }

        // ---- Hand ----

        [Fact]
        public void HandSize_NeverDropsBelowTwo()
        {
            // A -2 core on the default hand of 3 would leave 1 card, which reads as a
            // broken board — GameSession.cs:132-134 floors it at 2.
            var g = new GameSession(Config(50, 0.0, 5, 3, 2, 3, 4, 5, 6), null,
                new ItemModifiers { HandSizeDelta = -2 });
            Assert.Equal(2, g.Hand.Count);
        }

        // ---- The preview/play invariant ----

        [Fact]
        public void PreviewPlay_AgreesWithPlayCard_AcrossGeneratedAccounts()
        {
            // The whole perfect-information claim rests on this: what the board shows
            // on hover must be what actually happens. Property-checked over the real
            // generator output rather than a handful of hand-picked cases.
            for (int seed = 0; seed < 200; seed++)
            {
                for (int tier = 0; tier <= 5; tier++)
                {
                    AccountConfig cfg = AccountGenerator.Generate(seed, tier, null);
                    if (cfg == null) continue;

                    var live = new GameSession(cfg);
                    for (int i = 0; i < live.Hand.Count; i++)
                    {
                        PlayPreview preview = live.PreviewPlay(i);

                        GameSession probe = live.Clone();
                        probe.PlayCard(i, DrawMode.Random, true);

                        Assert.Equal(ExpectedStatus(preview.Outcome), probe.Status);
                        Assert.Equal(preview.Balance, probe.Balance);
                    }
                }
            }
        }

        private static GameStatus ExpectedStatus(PlayOutcome outcome)
        {
            switch (outcome)
            {
                case PlayOutcome.Win: return GameStatus.Won;
                case PlayOutcome.Overshoot: return GameStatus.LostOvershoot;
                case PlayOutcome.OutOfTurns: return GameStatus.LostTurns;
                default: return GameStatus.Playing;
            }
        }

        // ---- Clone isolation (the solver depends on this) ----

        [Fact]
        public void Clone_DoesNotShareStateWithTheOriginal()
        {
            var original = new GameSession(Config(40, 0.10, 5, 3, 5, 6, 7, 8, 9));
            GameSession copy = original.Clone();

            copy.PlayCard(0, DrawMode.Aggressive, true);

            Assert.Equal(40, original.Balance);
            Assert.Equal(GameStatus.Playing, original.Status);
            Assert.NotEqual(original.Balance, copy.Balance);
        }
    }
}
