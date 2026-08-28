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
        /// Node budget for one search — the only bound, and deliberately so.
        ///
        /// It used to share the job with a wall-clock cap, which made the answer depend
        /// on how loaded the machine was: the same seed could solve on one run and time
        /// out on the next, so "reproducible run" was never actually true. Counting nodes
        /// is machine-independent, so the search is now a pure function of the account.
        /// Keep it that way — never reintroduce a clock here.
        ///
        /// Exhausting the budget reports "not solvable", so the generator skips that
        /// account and draws another, bounding worst-case generation. Large enough that
        /// ordinary accounts finish well within it, so false negatives are rare.
        /// </summary>
        private const int NodeBudget = 400000;

        /// <summary>As above, applying an equipped-item loadout.</summary>
        public static bool TrySolve(AccountConfig config, ItemModifiers mods, out List<int> winningLine)
        {
            winningLine = new List<int>();
            if (config.ShuffleDeck)
                return false; // undefined for shuffled decks — author puzzles with ShuffleDeck=false

            var root = new GameSession(config, null, mods);
            int budget = NodeBudget;
            return Search(root, new HashSet<ulong>(), winningLine, ref budget, BuildReachBound(config));
        }

        /// <summary>
        /// Most of a generation's time goes on accounts that turn out to be unsolvable,
        /// and rejecting one means exhausting its whole tree — move ordering cannot help
        /// there, because there is no win to find sooner. This is the bound that makes
        /// rejection cheap.
        ///
        /// <c>Reach[k]</c> is the most a player could possibly remove from the balance in
        /// k turns: the deck's biggest face value, k times. It also ignores interest,
        /// which only ever pushes the balance the wrong way. Both make it optimistic,
        /// which is exactly what an admissible bound must be. If even that cannot reach
        /// the win band, no line can, and the subtree is dropped without expanding a node.
        ///
        /// It is tempting to tighten this to "the sum of the k largest cards", since a
        /// card leaves the pile once played. That bound is wrong: the discard reshuffles
        /// back in when the draw pile empties, so a five-card deck can spend its biggest
        /// card twice inside five turns and remove more than the deck's total. A
        /// differential test against a brute-force oracle caught exactly that.
        ///
        /// Precomputed per account, so the check itself is one array read per node.
        /// </summary>
        private static int[] BuildReachBound(AccountConfig config)
        {
            int deckMax = 0;
            foreach (int v in config.DeckValues)
                if (v > deckMax) deckMax = v;

            // One slot per turn the account could conceivably run, plus headroom for
            // turn-extending cores.
            int span = config.Turns + config.DeckValues.Count + 16;
            var reach = new int[span + 1];
            for (int k = 1; k <= span; k++)
                reach[k] = reach[k - 1] + deckMax;
            return reach;
        }

        private static readonly DrawMode[] SteerModes = { DrawMode.Defensive, DrawMode.Aggressive };

        private static bool Search(GameSession g, HashSet<ulong> visited, List<int> line, ref int budget, int[] reach)
        {
            if (g.Status == GameStatus.Won) return true;
            if (g.IsOver) return false;
            if (--budget <= 0) return false;   // budget exhausted → treat as unsolvable, skip this account

            // Admissible cut: even spending the biggest cards every remaining turn cannot
            // bring the balance down into the band, so nothing below this node can win.
            int turns = g.TurnsLeft;
            if (turns < reach.Length && g.Balance - reach[turns] > g.WinHigh) return false;

            if (!visited.Add(g.StateHash())) return false;

            // Branch on (which distinct card to play) x (draw steer). Equal-valued
            // cards are interchangeable; identical resulting states are pruned by the
            // visited set (so the extra steer branch collapses when no draw happens).
            //
            // Each distinct card is scored once up front with PreviewPlay, which costs
            // nothing (no clone, no allocation) and pays for itself twice:
            //
            //  1. A card that overshoots or burns the last turn can never lead to a win,
            //     so the branch is dropped before paying for a Clone. The old loop built
            //     the child, played it, recursed, and let Search bounce off IsOver.
            //  2. The survivors are tried closest-to-zero first. Most accounts are
            //     solvable, so the search almost always ends in success, and success time
            //     is dominated by how fast it stumbles into a winning line — order is
            //     worth far more here than raw node throughput.
            //
            // PreviewPlay is safe to trust as a stand-in for actually playing: it mirrors
            // PlayCard's ordering by construction, and a test pins the two together over
            // generated accounts.
            IReadOnlyList<Card> hand = g.Hand;
            int n = hand.Count;
            Span<int> candidate = stackalloc int[n];
            Span<int> landing = stackalloc int[n];
            int count = 0;

            for (int i = 0; i < n; i++)
            {
                if (AlreadyTried(hand, i)) continue;

                PlayPreview p = g.PreviewPlay(i);
                if (p.Outcome == PlayOutcome.Win)
                {
                    line.Add(hand[i].Value);
                    return true;
                }
                if (p.Outcome != PlayOutcome.Continue) continue;   // overshoot / out of turns: dead

                candidate[count] = i;
                landing[count] = p.Balance;
                count++;
            }

            // Insertion sort — count is the number of distinct cards in hand, a handful.
            for (int a = 1; a < count; a++)
            {
                int ci = candidate[a], li = landing[a];
                int b = a - 1;
                while (b >= 0 && landing[b] > li)
                {
                    candidate[b + 1] = candidate[b];
                    landing[b + 1] = landing[b];
                    b--;
                }
                candidate[b + 1] = ci;
                landing[b + 1] = li;
            }

            for (int k = 0; k < count; k++)
            {
                int i = candidate[k];
                int value = hand[i].Value;

                foreach (DrawMode mode in SteerModes)
                {
                    GameSession child = g.Clone();
                    child.PlayCard(i, mode, true); // deterministic: secure the extreme of the steer
                    line.Add(value);
                    if (Search(child, visited, line, ref budget, reach)) return true;
                    line.RemoveAt(line.Count - 1);
                }
            }
            return false;
        }

        /// <summary>
        /// True if an earlier hand slot holds the same face value, so this slot is a
        /// duplicate branch. A linear scan beats the HashSet it replaced: hands are a
        /// handful of cards, and the set was one allocation per node.
        /// </summary>
        private static bool AlreadyTried(IReadOnlyList<Card> hand, int index)
        {
            int value = hand[index].Value;
            for (int j = 0; j < index; j++)
                if (hand[j].Value == value) return true;
            return false;
        }
    }
}
