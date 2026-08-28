namespace AccountDown.Core
{
    /// <summary>
    /// What a stamp does to the face value of the one card it is pressed onto.
    /// Arithmetic only — that is the whole point of the layer. A player who sees the
    /// glyph already knows the rule, so the catalogue can grow without the amount there
    /// is to learn growing with it.
    /// </summary>
    public enum StampOp
    {
        /// <summary>Flip the sign: the play adds to the balance instead of removing from it.</summary>
        Negate,
        /// <summary>Twice the face value.</summary>
        Double,
        /// <summary>Half the face value, rounded down.</summary>
        Halve,
        /// <summary>Square root. Only legal on a perfect square.</summary>
        Sqrt,
        /// <summary>One more.</summary>
        Increment,
        /// <summary>One less. Not legal on a 1, which would make the play do nothing.</summary>
        Decrement,
    }

    /// <summary>
    /// A stamp: one arithmetic operator the player can press onto a single card play.
    ///
    /// Design contract (Docs/도장_시스템_설계.md §3.1) — a stamp is deliberately
    /// **optional, free, band-neutral and immediate**. Because of that,
    /// <see cref="AccountSolver"/> never has to model stamps: the winning line it found
    /// without them is still available at every node, so an account verified stamp-free
    /// stays clearable however the player stamps. Break any of those four and the
    /// fairness gate silently stops meaning anything.
    ///
    /// In particular a stamp must never cost a turn, a card or a discard, and must never
    /// narrow the win band. Risk belongs in the arithmetic — doubling a card can
    /// overshoot and lose the account, and that is the intended kind of trade.
    /// </summary>
    public sealed class StampDefinition
    {
        public string Id;
        public StampOp Op;

        /// <summary>The glyph shown on the stamp. Language-neutral; needs no translation.</summary>
        public string Symbol;

        /// <summary>Bureaucratic in-world name, so the desk keeps its voice.</summary>
        public string Name => Loc.T("stamp." + Id + ".name");

        /// <summary>What it does, in words, for the pick screen.</summary>
        public string Desc => Loc.T("stamp." + Id + ".desc");

        /// <summary>True if this stamp produces a sensible play for the given face value.</summary>
        public bool CanApplyTo(int cardValue)
        {
            switch (Op)
            {
                case StampOp.Sqrt:
                    // Only exact roots. A stamp that silently rounded would stop being
                    // the operator its glyph promises.
                    return cardValue > 0 && IsPerfectSquare(cardValue);
                case StampOp.Decrement:
                    // 1 - 1 = 0 burns a turn and moves nothing; that reads as a bug.
                    return cardValue > 1;
                case StampOp.Halve:
                    // 1 / 2 floors to 0, same problem.
                    return cardValue > 1;
                default:
                    return cardValue != 0;
            }
        }

        /// <summary>
        /// The face value this play actually spends. Returns the value unchanged when
        /// the stamp does not apply, so a caller that skips <see cref="CanApplyTo"/>
        /// gets a plain play rather than nonsense.
        /// </summary>
        public int Apply(int cardValue)
        {
            if (!CanApplyTo(cardValue)) return cardValue;

            switch (Op)
            {
                case StampOp.Negate:    return -cardValue;
                case StampOp.Double:    return cardValue * 2;
                case StampOp.Halve:     return cardValue / 2;          // floors, per §3.3
                case StampOp.Sqrt:      return IntSqrt(cardValue);
                case StampOp.Increment: return cardValue + 1;
                case StampOp.Decrement: return cardValue - 1;
                default:                return cardValue;
            }
        }

        internal static bool IsPerfectSquare(int n)
        {
            if (n < 0) return false;
            int r = IntSqrt(n);
            return r * r == n;
        }

        /// <summary>Integer square root by search — the values here are single digits to low teens.</summary>
        internal static int IntSqrt(int n)
        {
            if (n <= 0) return 0;
            int r = 0;
            while ((r + 1) * (r + 1) <= n) r++;
            return r;
        }
    }

    /// <summary>
    /// The starting operator set. Ordered roughly by how much it changes a play, which
    /// is also the order the offer pool draws on.
    /// </summary>
    public static class StampLibrary
    {
        public static readonly StampDefinition Negate = new StampDefinition
        {
            Id = "negate", Op = StampOp.Negate, Symbol = "±",
            // Raising the balance to land on zero later is the most interesting thing a
            // stamp can do here, and the countdown keeps it honest: stalling costs turns.
        };

        public static readonly StampDefinition Double = new StampDefinition
        {
            Id = "double", Op = StampOp.Double, Symbol = "x2",
        };

        public static readonly StampDefinition Halve = new StampDefinition
        {
            Id = "halve", Op = StampOp.Halve, Symbol = "/2",
        };

        public static readonly StampDefinition Sqrt = new StampDefinition
        {
            Id = "sqrt", Op = StampOp.Sqrt, Symbol = "√",
            // Conditional, so the generator biases a perfect square into the deck of any
            // account where this is held — otherwise a whole account can pass with the
            // stamp unusable, which reads as a dead slot rather than a puzzle.
        };

        public static readonly StampDefinition Increment = new StampDefinition
        {
            Id = "increment", Op = StampOp.Increment, Symbol = "+1",
        };

        public static readonly StampDefinition Decrement = new StampDefinition
        {
            Id = "decrement", Op = StampOp.Decrement, Symbol = "-1",
        };

        public static readonly StampDefinition[] All =
        {
            Negate, Double, Halve, Sqrt, Increment, Decrement,
        };

        /// <summary>The stamp with this id, or null. Saved runs store ids, not definitions.</summary>
        public static StampDefinition ById(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (StampDefinition s in All)
                if (s.Id == id) return s;
            return null;
        }
    }
}
