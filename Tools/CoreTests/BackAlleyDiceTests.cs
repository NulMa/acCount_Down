using Xunit;

namespace AccountDown.Core.Tests
{
    /// <summary>
    /// C-02 / Docs/무작위_효과_검증.md class A. The dice are the harder half of the rule:
    /// unlike the envelope, the roll actually changes the account's difficulty. It is
    /// safe only because it settles in <see cref="RunManager.Loadout"/> — the very thing
    /// the generator verifies against — so by the time an account exists, the coin has
    /// already landed.
    ///
    /// The properties below are what would have to break for that to stop being true.
    /// </summary>
    public class BackAlleyDiceTests
    {
        private static RunManager Gambling(int seed, int ascension = 0)
        {
            var run = new RunManager(seed, 3, 5, ascension);
            run.AddItem(ItemLibrary.BackAlleyDice);
            return run;
        }

        [Fact]
        public void TheDefinitionCarriesNoFixedInterestOfItsOwn()
        {
            // The flip must not leak into ItemModifiers, which the solver consumes and
            // which has to be settled. The gamble lives in its own two fields.
            ItemDefinition d = ItemLibrary.BackAlleyDice;
            Assert.True(d.IsCoinFlip);
            Assert.Equal(1.0, d.InterestRateMul, 6);
            Assert.Equal(1.0, ItemModifiers.From(new[] { d }).InterestRateMul, 6);
        }

        [Fact]
        public void ReadingTheLoadoutTwiceGivesTheSameAnswer()
        {
            // Loadout is a property; a roll that re-rolled per read would mean the board
            // and the generator disagreed about the account being played.
            var run = Gambling(808);
            for (int i = 0; i < 6; i++)
            {
                double a = run.Loadout.InterestRateMul;
                double b = run.Loadout.InterestRateMul;
                Assert.Equal(a, b, 9);
                run.Advance();
            }
        }

        [Fact]
        public void TheRollLandsOnOneOfExactlyTwoValues()
        {
            var run = Gambling(4);
            while (!run.RunComplete)
            {
                double mul = run.Loadout.InterestRateMul;
                bool good = System.Math.Abs(mul - 0.5) < 1e-9;
                bool bad = System.Math.Abs(mul - 1.5) < 1e-9;
                Assert.True(good || bad, $"interest settled on {mul}, which is neither side");
                run.Advance();
            }
        }

        [Fact]
        public void ItReallyDoesChangeFromAccountToAccount()
        {
            // A "gamble" that lands the same way all fifteen times is a fixed core with
            // extra steps.
            var run = Gambling(31);
            bool sawGood = false, sawBad = false;
            while (!run.RunComplete)
            {
                if (run.CoinFlipWon(ItemLibrary.BackAlleyDice)) sawGood = true; else sawBad = true;
                run.Advance();
            }
            Assert.True(sawGood && sawBad, "the coin never changed sides across a whole run");
        }

        [Fact]
        public void TheCoinIsNotWildlyBiased()
        {
            int good = 0, total = 0;
            for (int seed = 1; seed <= 80; seed++)
            {
                var run = Gambling(seed);
                while (!run.RunComplete)
                {
                    if (run.CoinFlipWon(ItemLibrary.BackAlleyDice)) good++;
                    total++;
                    run.Advance();
                }
            }
            double rate = (double)good / total;
            Assert.InRange(rate, 0.40, 0.60);
        }

        [Fact]
        public void TheSameSeedRollsTheSameWay()
        {
            // The reason RunSnapshot needs no field for it.
            string Trace(int seed)
            {
                var run = Gambling(seed);
                var sb = new System.Text.StringBuilder();
                while (!run.RunComplete)
                {
                    sb.Append(run.CoinFlipWon(ItemLibrary.BackAlleyDice) ? 'G' : 'B');
                    run.Advance();
                }
                return sb.ToString();
            }

            Assert.Equal(Trace(77), Trace(77));
            Assert.NotEqual(Trace(77), Trace(78));
        }

        [Fact]
        public void ASavedGambleResumesToTheSameAccounts()
        {
            var run = Gambling(9001);
            run.Advance();
            run.Advance();

            RunManager restored = RunManager.FromSnapshot(run.Capture());
            Assert.NotNull(restored);

            // If the flip were stored rather than derived, a save that dropped it would
            // rebuild a different account here — and the player would resume into a
            // puzzle they had never seen.
            Assert.Equal(run.Loadout.InterestRateMul, restored.Loadout.InterestRateMul, 9);
            Assert.Equal(run.CurrentAccount().InitialBalance, restored.CurrentAccount().InitialBalance);
            Assert.Equal(run.CurrentAccount().DeckValues, restored.CurrentAccount().DeckValues);
        }

        [Fact]
        public void EveryAccountIsClearableWhicheverWayItFalls()
        {
            // The point of class A. The bad side raises interest, and the generator
            // absorbs it because it knew before it built the account.
            for (int seed = 200; seed < 220; seed++)
            {
                var run = Gambling(seed);
                while (!run.RunComplete)
                {
                    AccountConfig cfg = run.CurrentAccount();
                    Assert.NotNull(cfg);
                    Assert.True(AccountSolver.IsSolvable(cfg, run.Loadout),
                        $"seed {seed}, account {run.AccountNumber} unsolvable "
                        + $"(roll={(run.CoinFlipWon(ItemLibrary.BackAlleyDice) ? "good" : "bad")})");
                    run.Advance();
                }
            }
        }

        [Fact]
        public void ItStacksWithAscensionWithoutBreakingAnything()
        {
            // Both push on the same number from different directions; neither may produce
            // an account the generator cannot honour.
            for (int level = 0; level <= Ascension.MaxLevel; level++)
            {
                var run = Gambling(4242 + level, level);
                while (!run.RunComplete)
                {
                    Assert.True(AccountSolver.IsSolvable(run.CurrentAccount(), run.Loadout),
                        $"ascension {level}, account {run.AccountNumber} unsolvable while gambling");
                    run.Advance();
                }
            }
        }

        [Fact]
        public void TheBadSideIsTheMeasuredOneNotTheDesignedOne()
        {
            // x2.0 forced the generator's tier retreat 41 times in 900 accounts; x1.5
            // measured zero. Pinning it here so a later "make it spicier" edit has to
            // re-run that measurement rather than just raising the number.
            Assert.Equal(1.5, ItemLibrary.BackAlleyDice.CoinFlipBadMul, 6);
            Assert.Equal(0.5, ItemLibrary.BackAlleyDice.CoinFlipGoodMul, 6);
        }

        [Fact]
        public void AnEventNeverHandsYouAGamble()
        {
            // A grant is compensation for a branch taken blind, so it has to be legible.
            // Guarantor in particular charges run-long interest for the core it gives —
            // handing over a core that also re-rolls interest stacks two surprises on one
            // stat, and it silently broke the "grant × persistent weight" identity that
            // GuarantorPaysACoreAndChargesInterestForIt checks.
            for (int seed = 1; seed <= 120; seed++)
            {
                var run = new RunManager(seed, 3, 5, 0);
                for (int i = 0; i < 4; i++)
                {
                    run.ApplyEventChoice(new EventChoice { Key = "grant", GrantRandomItem = true });
                    run.Advance();
                }
                foreach (ItemDefinition it in run.Items)
                {
                    Assert.False(it.IsCoinFlip, $"seed {seed}: an event granted a gamble");
                    Assert.False(it.ResolvesToRandomItem, $"seed {seed}: an event granted an envelope");
                }
            }
        }

        [Fact]
        public void TheGambleIsStillSomethingYouCanChooseFromTheTable()
        {
            // Barring it from grants must not bar it from the offer, or it would be
            // unreachable content.
            bool offered = false;
            for (int seed = 1; seed <= 40 && !offered; seed++)
            {
                var run = new RunManager(seed, 3, 5, 0);
                while (!run.RunComplete && !offered)
                {
                    foreach (ItemDefinition it in run.OfferItems(3))
                        if (it.Id == ItemLibrary.BackAlleyDice.Id) offered = true;
                    run.Advance();
                }
            }
            Assert.True(offered, "the dice never reached an item table in 40 runs");
        }

        [Fact]
        public void ANonGamblingCoreIsUnaffected()
        {
            var run = new RunManager(5, 3, 5, 0);
            run.AddItem(ItemLibrary.Overdraft);
            Assert.False(run.CoinFlipWon(ItemLibrary.Overdraft));
            Assert.False(run.CoinFlipWon(null));
        }

        [Fact]
        public void ItemIndexIsStableAndNotAStringHash()
        {
            // The roll is seeded off this. string.GetHashCode is randomised per process
            // on .NET Core, which would re-roll a resumed run into different accounts —
            // the stamp layer already hit exactly that.
            Assert.Equal(ItemLibrary.IndexOf(ItemLibrary.BackAlleyDice),
                         ItemLibrary.IndexOf(ItemLibrary.BackAlleyDice));
            Assert.True(ItemLibrary.IndexOf(ItemLibrary.Overdraft) >= 0);
            Assert.Equal(-1, ItemLibrary.IndexOf(ItemLibrary.MysteryEnvelope));
            Assert.Equal(-1, ItemLibrary.IndexOf(null));
        }
    }
}
