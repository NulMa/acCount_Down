using System;
using System.Collections.Generic;

namespace AccountDown.Core
{
    /// <summary>
    /// Deterministic solvability checker for hand-authored puzzle accounts.
    /// Depth-first searches the decision tree (which card to play each turn) and
    /// reports whether a line reaching exactly-0 exists.
    ///
    /// Requires <see cref="AccountConfig.ShuffleDeck"/> == false: the draw order
    /// must be deterministic for the search (and for the answer) to be meaningful.
    /// </summary>
    public static class AccountSolver
    {
        /// <summary>True if some sequence of plays lands within the win band.</summary>
        public static bool IsSolvable(AccountConfig config) => TrySolve(config, null, out _);

        /// <summary>True if solvable with the given equipped-item loadout (smoke test).</summary>
        public static bool IsSolvable(AccountConfig config, ItemModifiers mods) => TrySolve(config, mods, out _);

        /// <summary>
        /// As <see cref="IsSolvable(AccountConfig)"/>, but also returns one winning
        /// line as the ordered list of played card face values.
        /// </summary>
        public static bool TrySolve(AccountConfig config, out List<int> winningLine)
            => TrySolve(config, null, out winningLine);

        /// <summary>
        /// Node budget for one search. The tree explodes with turn count and hand
        /// size (a big loadout at a high tier can take seconds), which would stutter
        /// account loads. Exhausting the budget reports "not solvable", so the
        /// generator simply skips that account and draws another — bounding the
        /// worst-case generation time. Large enough that ordinary accounts finish
        /// well within it, so it almost never causes a false negative.
        /// </summary>
        private const int NodeBudget = 400000;         // safety net; the time cap below is the real bound
        private const double TimeBudgetMs = 80.0;       // wall-clock cap per search — a big loadout at a high
                                                        // tier can otherwise take seconds and freeze the load

        /// <summary>As above, applying an equipped-item loadout.</summary>
        public static bool TrySolve(AccountConfig config, ItemModifiers mods, out List<int> winningLine)
        {
            winningLine = new List<int>();
            if (config.ShuffleDeck)
                return false; // undefined for shuffled decks — author puzzles with ShuffleDeck=false

            var root = new GameSession(config, null, mods);
            int budget = NodeBudget;
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(TimeBudgetMs);
            return Search(root, new HashSet<string>(), winningLine, ref budget, deadline);
        }

        private static readonly DrawMode[] SteerModes = { DrawMode.Defensive, DrawMode.Aggressive };

        private static bool Search(GameSession g, HashSet<string> visited, List<int> line, ref int budget, DateTime deadline)
        {
            if (g.Status == GameStatus.Won) return true;
            if (g.IsOver) return false;
            if (--budget <= 0) return false;   // budget exhausted → treat as unsolvable, skip this account
            // Cheap periodic clock check (every 1024 nodes) so one search can't run for seconds.
            if ((budget & 0x3FF) == 0 && DateTime.UtcNow > deadline) return false;

            if (!visited.Add(g.StateSignature())) return false;

            // Branch on (which distinct card to play) x (draw steer). Equal-valued
            // cards are interchangeable; identical resulting states are pruned by the
            // visited set (so the extra steer branch collapses when no draw happens).
            var tried = new HashSet<int>();
            IReadOnlyList<Card> hand = g.Hand;
            for (int i = 0; i < hand.Count; i++)
            {
                int value = hand[i].Value;
                if (!tried.Add(value)) continue;

                foreach (DrawMode mode in SteerModes)
                {
                    GameSession child = g.Clone();
                    child.PlayCard(i, mode, true); // deterministic: secure the extreme of the steer
                    line.Add(value);
                    if (Search(child, visited, line, ref budget, deadline)) return true;
                    line.RemoveAt(line.Count - 1);
                }
            }
            return false;
        }
    }
}
