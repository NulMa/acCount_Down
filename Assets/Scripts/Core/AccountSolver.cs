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

        /// <summary>As above, applying an equipped-item loadout.</summary>
        public static bool TrySolve(AccountConfig config, ItemModifiers mods, out List<int> winningLine)
        {
            winningLine = new List<int>();
            if (config.ShuffleDeck)
                return false; // undefined for shuffled decks — author puzzles with ShuffleDeck=false

            var root = new GameSession(config, null, mods);
            return Search(root, new HashSet<string>(), winningLine);
        }

        private static readonly DrawMode[] SteerModes = { DrawMode.Defensive, DrawMode.Aggressive };

        private static bool Search(GameSession g, HashSet<string> visited, List<int> line)
        {
            if (g.Status == GameStatus.Won) return true;
            if (g.IsOver) return false;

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
                    if (Search(child, visited, line)) return true;
                    line.RemoveAt(line.Count - 1);
                }
            }
            return false;
        }
    }
}
