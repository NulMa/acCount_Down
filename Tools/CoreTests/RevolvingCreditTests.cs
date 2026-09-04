using Xunit;

namespace AccountDown.Core.Tests
{
    /// <summary>
    /// C-02's last item. Two new hooks, both deterministic and both settled before the
    /// next account is generated — so neither needs the random-effect argument, they just
    /// ride the fairness gate the way every other event effect does.
    /// </summary>
    public class RevolvingCreditTests
    {
        [Fact]
        public void TheEventIsInThePool()
        {
            Assert.Contains(EventLibrary.All, e => e.Id == "revolving_credit");
            Assert.NotNull(EventLibrary.ById("revolving_credit"));
            Assert.Equal(10, EventLibrary.All.Length);
        }

        [Fact]
        public void SettlingUpWaivesExactlyTheOpeningTurn()
        {
            var cfg = new AccountConfig(40, 0.20, 6, 3, new[] { 1, 1, 1, 1, 1, 1, 1 });
            var mods = new ItemModifiers { SkipInterestTurns = 1 };

            var grace = new GameSession(cfg, null, mods);
            var plain = new GameSession(cfg, null, null);

            // First turn: the waived session takes no interest, the plain one does.
            grace.PlayCard(0);
            plain.PlayCard(0);
            Assert.Equal(39, grace.Balance);
            Assert.True(plain.Balance > 39, "the control session was not charged interest");

            // Second turn: the grace period is spent, so interest resumes.
            int before = grace.Balance;
            grace.PlayCard(0);
            Assert.True(grace.Balance > before - 1, "interest did not resume after the waived turn");
        }

        [Fact]
        public void ZeroWaivedTurnsChangesNothing()
        {
            var cfg = new AccountConfig(40, 0.20, 6, 3, new[] { 1, 1, 1, 1, 1, 1, 1 });
            var a = new GameSession(cfg, null, new ItemModifiers { SkipInterestTurns = 0 });
            var b = new GameSession(cfg, null, null);
            a.PlayCard(0);
            b.PlayCard(0);
            Assert.Equal(b.Balance, a.Balance);
        }

        [Fact]
        public void ThePreviewAgreesWithThePlay()
        {
            // The preview is what the player decides on; showing interest that the play
            // will not charge would make the grace period read as a lie.
            var cfg = new AccountConfig(40, 0.20, 6, 3, new[] { 1, 2, 3, 4, 5, 6, 7 });
            var session = new GameSession(cfg, null, new ItemModifiers { SkipInterestTurns = 2 });

            for (int turn = 0; turn < 3 && session.Status == GameStatus.Playing; turn++)
            {
                PlayPreview p = session.PreviewPlay(0);
                int predicted = p.Balance;
                session.PlayCard(0);
                if (session.Status != GameStatus.Playing) break;
                Assert.Equal(predicted, session.Balance);
            }
        }

        [Fact]
        public void TheWaiverSurvivesACloneSoTheSolverSeesIt()
        {
            // Derived from the countdown rather than stored, so Clone carries it with no
            // extra field — but that only holds while the derivation is right.
            var cfg = new AccountConfig(40, 0.20, 6, 3, new[] { 1, 1, 1, 1, 1, 1, 1 });
            var session = new GameSession(cfg, null, new ItemModifiers { SkipInterestTurns = 1 });

            GameSession clone = session.Clone();
            session.PlayCard(0);
            clone.PlayCard(0);
            Assert.Equal(session.Balance, clone.Balance);
            Assert.Equal(session.StateHash(), clone.StateHash());
        }

        [Fact]
        public void AGracePeriodNeverMakesAnAccountUnclearable()
        {
            // It only ever removes a charge, so the generator absorbs it — but it does
            // reach the solver, so the account is verified with it rather than despite it.
            for (int seed = 700; seed < 715; seed++)
            {
                var run = new RunManager(seed, 3, 5, 0);
                run.ApplyEventChoice(EventLibrary.RevolvingCredit.B);
                run.Advance();

                AccountConfig cfg = run.CurrentAccount();
                Assert.NotNull(cfg);
                // CurrentMods, not Loadout — the waiver is a pending event effect, and
                // checking against the standing build alone is what exposed the bug that
                // the board was building its session the same wrong way.
                Assert.True(AccountSolver.IsSolvable(cfg, run.CurrentMods),
                    $"seed {seed}: an account with a waived opening turn is unsolvable");
            }
        }

        [Fact]
        public void RollingOverCarriesTheLandingForward()
        {
            var run = new RunManager(4242, 3, 5, 0);
            int plainBalance = new RunManager(4242, 3, 5, 0).CurrentAccount().InitialBalance;

            run.RecordLanding(2);                                  // left 2 on the table
            run.ApplyEventChoice(EventLibrary.RevolvingCredit.A);
            run.Advance();

            Assert.Equal(2, run.LastLandingError);

            // Not "control + 2". The carry is an *input to generation*, not an offset on
            // its output: the generator resamples the balance on every attempt, so a
            // different delta means a different number of retries and a different
            // account. What must hold is that the carry changed something and the result
            // is still clearable.
            var control = new RunManager(4242, 3, 5, 0);
            control.Advance();
            Assert.NotEqual(control.CurrentAccount().InitialBalance,
                            run.CurrentAccount().InitialBalance);
            Assert.True(AccountSolver.IsSolvable(run.CurrentAccount(), run.CurrentMods));
            Assert.NotEqual(plainBalance, run.CurrentAccount().InitialBalance);
        }

        [Fact]
        public void ANegativeLandingRollsForwardAsACredit()
        {
            var run = new RunManager(99, 3, 5, 0);
            run.RecordLanding(-3);                                 // overpaid, within band
            run.ApplyEventChoice(EventLibrary.RevolvingCredit.A);
            run.Advance();

            var control = new RunManager(99, 3, 5, 0);
            control.Advance();
            Assert.NotEqual(control.CurrentAccount().InitialBalance,
                            run.CurrentAccount().InitialBalance);
            Assert.True(AccountSolver.IsSolvable(run.CurrentAccount(), run.CurrentMods));
        }

        [Fact]
        public void AnExactLandingCarriesNothing()
        {
            // The honest default: with no band-widening core, landing is exact-zero and
            // rolling it over is a choice that does nothing. Documented, not hidden.
            var run = new RunManager(1234, 3, 5, 0);
            run.RecordLanding(0);
            run.ApplyEventChoice(EventLibrary.RevolvingCredit.A);
            run.Advance();

            var control = new RunManager(1234, 3, 5, 0);
            control.Advance();
            Assert.Equal(control.CurrentAccount().InitialBalance, run.CurrentAccount().InitialBalance);
        }

        [Fact]
        public void ACarriedAccountIsStillClearable()
        {
            // The point of routing the carry through the pending balance delta: the
            // generator verifies the adjusted account, exactly as it does for Hostile
            // Deposit.
            for (int seed = 800; seed < 815; seed++)
                foreach (int landing in new[] { -3, -1, 0, 2, 4 })
                {
                    var run = new RunManager(seed, 3, 5, 0);
                    run.RecordLanding(landing);
                    run.ApplyEventChoice(EventLibrary.RevolvingCredit.A);
                    run.Advance();

                    AccountConfig cfg = run.CurrentAccount();
                    Assert.NotNull(cfg);
                    Assert.True(cfg.InitialBalance >= 1, "a carry drove the balance below 1");
                    Assert.True(AccountSolver.IsSolvable(cfg, run.CurrentMods),
                        $"seed {seed}, carry {landing}: unsolvable");
                }
        }

        [Fact]
        public void TheChoicesCompose()
        {
            ItemModifiers m = ItemModifiers.From(null)
                .Plus(EventLibrary.RevolvingCredit.B.NextAccountMods);
            Assert.Equal(1, m.SkipInterestTurns);
            Assert.Equal(1, m.Copy().SkipInterestTurns);

            Assert.True(EventLibrary.RevolvingCredit.A.CarryLandingError);
            Assert.False(EventLibrary.RevolvingCredit.B.CarryLandingError);
        }

        [Fact]
        public void ARunWithTheEventStillFinishes()
        {
            for (int seed = 900; seed < 906; seed++)
            {
                var run = new RunManager(seed, 3, 5, 0);
                run.AddItem(ItemLibrary.LaundryMachine);   // widens the band, so a carry is real

                while (!run.RunComplete)
                {
                    Assert.True(AccountSolver.IsSolvable(run.CurrentAccount(), run.CurrentMods),
                        $"seed {seed}, account {run.AccountNumber} unsolvable");
                    if (run.AtAuditEnd)
                    {
                        run.RecordLanding(2);
                        run.ApplyEventChoice(EventLibrary.RevolvingCredit.A);
                    }
                    run.Advance();
                }
            }
        }
    }
}
