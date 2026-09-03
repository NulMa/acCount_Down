namespace AccountDown.Core
{
    /// <summary>
    /// Difficulty tiers above the base game, unlocked by clearing the one below.
    ///
    /// This is the answer to "why play a second run". The stamp layer gives a run its
    /// own shape; ascension gives the *next* run a reason to exist — the same fifteen
    /// accounts, played against a bank that has read your file.
    ///
    /// The ladder is built almost entirely from levers the solver ignores — discards and
    /// stamp slots, plus an interest rate the generator absorbs without complaint. That
    /// is what makes it safe: a harder level cannot produce an account that cannot be
    /// cleared, because it barely touches the accounts. Difficulty goes up; the promise
    /// the game makes does not change.
    ///
    /// Levels are cumulative — level 3 carries 1 and 2 as well.
    /// </summary>
    public static class Ascension
    {
        /// <summary>Base game. What a first-time player gets.</summary>
        public const int None = 0;

        /// <summary>Highest level defined. Clearing it is the end of the ladder.</summary>
        public const int MaxLevel = 5;

        public static int Clamp(int level)
            => level < None ? None : (level > MaxLevel ? MaxLevel : level);

        /// <summary>
        /// The rule changes level <paramref name="level"/> presses onto every account.
        ///
        /// Interest is raised additively, matching how cores stack (see
        /// <see cref="ItemModifiers.Apply"/>) — the reason is the same one: a
        /// multiplicative ladder compounds into a wall rather than a slope.
        /// </summary>
        public static ItemModifiers ModifiersFor(int level)
        {
            level = Clamp(level);
            var m = new ItemModifiers();

            // 1, 3 — the meter runs faster, then faster still.
            if (level >= 1) m.InterestRateMul += 0.15;
            if (level >= 3) m.InterestRateMul += 0.15;

            // 2, 5 — fewer second chances. Discards are solver-exempt: the search only
            // ever plays cards, so removing them cannot make an account unclearable, and
            // the generator never has to absorb the change.
            if (level >= 2) m.DiscardDelta -= 1;
            if (level >= 5) m.DiscardDelta -= 1;

            // No turn or hand-size lever, measured rather than assumed. Both feed account
            // generation, where the tier ramp is already spending its budget: at tier 8
            // the generator works hard to find a solvable deck, and taking a turn away
            // pushed it past what it could do. Its tier retreat then fired on 20-27% of
            // late accounts and handed back *easier* ones — measured average turns and
            // interest both fell as the level rose. A level harsh enough to force that is
            // broken, not hard.
            return m;
        }

        /// <summary>
        /// Stamp slots removed at this level.
        ///
        /// The best lever on the ladder, because stamps are exempt from the solver by
        /// design — taking one away cannot make an account unclearable, so it cannot
        /// provoke the tier retreat the way turns and hand size do. It also bites where
        /// an experienced player lives: fewer slots means the build has to commit.
        /// </summary>
        public static int StampSlotDeltaFor(int level)
        {
            level = Clamp(level);
            if (level >= 5) return -2;
            return level >= 4 ? -1 : 0;
        }

        // No starting-balance lever, and that is measured rather than cautious. Raising
        // the balance without also scaling the deck is expensive for the generator — the
        // same cards must reach a bigger number in the same turns. Over 600 accounts a
        // level, x1.10 forced the tier retreat 4 times and x1.20 forced it 160. The tier
        // ramp can afford it because it scales balance and deck together; ascension
        // cannot, so it does not touch the accounts at all.
        //
        // What that leaves is a ladder made almost entirely of things the solver ignores:
        // discards and stamp slots cannot render an account unclearable, and interest at
        // x1.30 measured zero retreats. The result is that every level is verifiably
        // harder and every level still generates exactly the run the ramp intended.
        //
        // It also reads better. Ascension does not make the bank meaner — it takes away
        // what you brought to it.

        /// <summary>One-line summary of what a level adds, by string-table key.</summary>
        public static string DescriptionKey(int level) => "ascension." + Clamp(level) + ".desc";

        /// <summary>Display name for the level, by string-table key.</summary>
        public static string NameKey(int level) => "ascension." + Clamp(level) + ".name";
    }
}
