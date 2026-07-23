namespace AccountDown.Core
{
    /// <summary>
    /// A simple greedy auto-player used as a difficulty proxy: if this brain-dead
    /// strategy already wins, the account is trivial. Generators reject
    /// greedy-winnable accounts when they want puzzles that require planning.
    /// </summary>
    public static class HeuristicPlayer
    {
        /// <summary>
        /// Plays greedily to completion (deterministic config assumed) and reports
        /// whether it reached exactly 0. Strategy: take an exact-0 landing if
        /// available; else the largest card that keeps balance &gt; 0; else the
        /// smallest card (forced overshoot).
        /// </summary>
        public static bool GreedyWins(AccountConfig config) => GreedyWins(config, null);

        /// <summary>As <see cref="GreedyWins(AccountConfig)"/>, with an equipped-item loadout.</summary>
        public static bool GreedyWins(AccountConfig config, ItemModifiers mods)
        {
            var g = new GameSession(config, null, mods);
            int guard = 0;
            while (!g.IsOver && guard++ < 10000)
            {
                var hand = g.Hand;
                int pick = -1;
                for (int i = 0; i < hand.Count; i++)
                    if (hand[i].Value == g.Balance) { pick = i; break; }

                if (pick < 0)
                {
                    int best = -1, bestVal = -1;
                    for (int i = 0; i < hand.Count; i++)
                    {
                        int v = hand[i].Value;
                        if (v < g.Balance && v > bestVal) { bestVal = v; best = i; }
                    }
                    if (best >= 0) pick = best;
                    else
                    {
                        int sm = -1, smVal = int.MaxValue;
                        for (int i = 0; i < hand.Count; i++)
                            if (hand[i].Value < smVal) { smVal = hand[i].Value; sm = i; }
                        pick = sm;
                    }
                }

                if (pick < 0) break; // empty hand — cannot act
                g.PlayCard(pick, DrawMode.Defensive, true); // deterministic draw for a reproducible proxy
            }
            return g.Status == GameStatus.Won;
        }
    }
}
