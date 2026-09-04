using System;
using System.Collections.Generic;

namespace AccountDown.Core
{
    /// <summary>Payload for <see cref="GameSession.CardSpent"/>.</summary>
    public readonly struct CardSpentInfo
    {
        public readonly Card Card;
        public readonly int BalanceBefore;
        public readonly int BalanceAfter;

        /// <summary>
        /// What the play actually removed. Equal to the card's face value unless a stamp
        /// rewrote it — a doubled 7 spends 14, a negated 7 spends -7 and puts money back.
        /// </summary>
        public readonly int SpentValue;

        public CardSpentInfo(Card card, int before, int after, int spentValue)
        {
            Card = card;
            BalanceBefore = before;
            BalanceAfter = after;
            SpentValue = spentValue;
        }
    }

    /// <summary>Payload for <see cref="GameSession.InterestApplied"/>.</summary>
    public readonly struct InterestInfo
    {
        public readonly int Amount;
        public readonly int BalanceBefore;
        public readonly int BalanceAfter;
        public InterestInfo(int amount, int before, int after) { Amount = amount; BalanceBefore = before; BalanceAfter = after; }
    }

    /// <summary>
    /// The pure-C# engine for one account: play a card, apply end-of-turn interest,
    /// draw the next card under the player's steer, and detect win/overshoot/turn-out.
    /// UnityEngine-free so it is unit-testable.
    ///
    /// Draw model (player agency, per design): each turn the player steers the draw —
    /// Aggressive pulls from cards above the deck median, Defensive from at/below,
    /// Random from the whole pile. The in-game draw is random within that pool;
    /// <see cref="AccountSolver"/> instead assumes the player secures the extreme of
    /// their steer (deterministic), which verifies a win is *possible*. The player's
    /// tools — steer, full-deck visibility, and a limited discard — realize it.
    /// </summary>
    public sealed class GameSession
    {
        private const int MaxDiscardsPerAccount = 2;

        private readonly AccountConfig _config;
        private readonly IRandomSource _random;
        private readonly ItemModifiers _mods;
        private readonly int _threshold;
        private readonly List<Card> _hand;
        private readonly List<Card> _drawPile;
        private readonly List<Card> _discardPile;

        /// <summary>The stamps the run is carrying. Constant for the account's lifetime.</summary>
        private readonly List<StampDefinition> _stamps;

        /// <summary>
        /// Bit per <see cref="_stamps"/> index, set once that stamp is pressed this
        /// account and cleared by <see cref="Reset"/>.
        ///
        /// A mask rather than a list of ids because <see cref="StateHash"/> folds it in:
        /// string hashes are randomized per process on .NET, and a hash that changes
        /// between runs is exactly the non-determinism T-02 removed.
        /// </summary>
        private int _usedStampMask;

        private int _discardsThisTurn;
        private int _discardsThisAccount;

        // ---- Art-event hooks (Docs/아트_애셋리스트.md §0) ----

        public event Action<CardSpentInfo> CardSpent;
        public event Action<InterestInfo> InterestApplied;
        public event Action<int> TurnCountChanged;
        public event Action Won;
        public event Action Overshoot;
        public event Action Lost;

        // ---- State ----

        public int Balance { get; private set; }
        public int TurnsLeft { get; private set; }
        public GameStatus Status { get; private set; }
        public double InterestRate => _config.InterestRate;
        public IReadOnlyList<Card> Hand => _hand;

        /// <summary>Cards still to be drawn this account (the visible deck the player plans around).</summary>
        public IReadOnlyList<Card> DrawPile => _drawPile;
        public int DrawPileCount => _drawPile.Count;

        /// <summary>Cards already spent this account (played or discarded). They reshuffle
        /// into the draw pile once it empties, so this is not a one-way counter.</summary>
        public int DiscardPileCount => _discardPile.Count;

        // Removed: PeekUpcoming(count), which returned the first cards in pile order.
        // It survived from the era when draws were sequential. Under the current model
        // the next card comes from whichever pool the player steers into, so "the next
        // few in the pile" names cards they may never see. DrawPile above exposes the
        // whole remaining set, which is the claim the game can actually keep.

        /// <summary>Value split between Defensive (&lt;=) and Aggressive (&gt;) draw pools — the deck median.</summary>
        public int DrawThreshold => _threshold;

        /// <summary>
        /// The clamped win band, resolved once. The modifiers cannot change while an
        /// account is live, and the solver reads this on every node of its search — so
        /// it is a field, not a property that re-clamps a few million times.
        /// </summary>
        private readonly int _bandLow;
        private readonly int _bandHigh;

        public int WinLow => _bandLow;
        public int WinHigh => _bandHigh;

        // ---- Stamps (Docs/도장_시스템_설계.md) ----

        /// <summary>The stamps the run carries into this account.</summary>
        public IReadOnlyList<StampDefinition> Stamps => _stamps;

        /// <summary>Index of this stamp in the held set, or -1 if the run is not carrying it.</summary>
        private int IndexOfStamp(StampDefinition stamp)
        {
            if (stamp == null) return -1;
            for (int i = 0; i < _stamps.Count; i++)
                if (_stamps[i].Id == stamp.Id) return i;
            return -1;
        }

        /// <summary>True once this stamp has been pressed this account.</summary>
        public bool IsStampUsed(StampDefinition stamp)
        {
            int i = IndexOfStamp(stamp);
            return i >= 0 && (_usedStampMask & (1 << i)) != 0;
        }

        /// <summary>
        /// True if the player may press <paramref name="stamp"/> onto the hand card at
        /// <paramref name="handIndex"/> right now: held, not yet spent this account, and
        /// meaningful on that face value (a root wants a perfect square).
        /// </summary>
        public bool CanUseStamp(StampDefinition stamp, int handIndex)
        {
            if (Status != GameStatus.Playing) return false;
            if (handIndex < 0 || handIndex >= _hand.Count) return false;

            int i = IndexOfStamp(stamp);
            if (i < 0) return false;
            if ((_usedStampMask & (1 << i)) != 0) return false;

            return stamp.CanApplyTo(_hand[handIndex].Value);
        }

        /// <summary>
        /// What the hand card at <paramref name="handIndex"/> would actually spend under
        /// this stamp — the number the board should print on the envelope. Falls back to
        /// the plain face value when the stamp cannot be used.
        /// </summary>
        public int EffectiveValue(int handIndex, StampDefinition stamp)
        {
            if (handIndex < 0 || handIndex >= _hand.Count) return 0;
            int face = _hand[handIndex].Value;
            return CanUseStamp(stamp, handIndex) ? stamp.Apply(face) : face;
        }

        /// <summary>Discards this account allows, after any modifier.</summary>
        public int DiscardAllowance => Math.Max(0, MaxDiscardsPerAccount + _mods.DiscardDelta);

        public int DiscardsLeftThisAccount => Math.Max(0, DiscardAllowance - _discardsThisAccount);
        public bool CanDiscard => Status == GameStatus.Playing && _discardsThisTurn < 1
            && _discardsThisAccount < DiscardAllowance && _hand.Count > 0;

        public int ProjectedInterest => (int)Math.Ceiling(Balance * _config.InterestRate * _mods.InterestRateMul);

        public bool IsOver => Status != GameStatus.Playing;

        public GameSession(AccountConfig config, IRandomSource random = null, ItemModifiers mods = null,
                           IReadOnlyList<StampDefinition> stamps = null)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _random = random ?? new SystemRandomSource();
            _mods = mods ?? new ItemModifiers();
            _threshold = Median(_config.DeckValues);
            _bandLow = _mods.BandLow;
            _bandHigh = _mods.BandHigh;
            _stamps = stamps != null ? new List<StampDefinition>(stamps) : new List<StampDefinition>();

            int deckSize = _config.DeckValues.Count;
            _hand = new List<Card>(deckSize);
            _drawPile = new List<Card>(deckSize);
            _discardPile = new List<Card>(deckSize);
            Reset();
        }

        /// <summary>
        /// Copy constructor behind <see cref="Clone"/>. Deliberately skips the public
        /// path: that one recomputes the deck median (a list copy plus a sort) and runs
        /// a full <see cref="Reset"/> to deal an opening hand that the copy then throws
        /// away. The solver builds one of these per node, so both were pure waste.
        /// </summary>
        private GameSession(GameSession source)
        {
            _config = source._config;
            _random = source._random;
            _mods = source._mods;
            _threshold = source._threshold;
            _bandLow = source._bandLow;
            _bandHigh = source._bandHigh;
            _stamps = source._stamps;                             // immutable for the account: shared, not copied
            _usedStampMask = source._usedStampMask;

            Balance = source.Balance;
            TurnsLeft = source.TurnsLeft;
            Status = source.Status;
            _discardsThisTurn = source._discardsThisTurn;
            _discardsThisAccount = source._discardsThisAccount;

            // List's copy constructor sizes exactly and block-copies — no growth churn.
            _hand = new List<Card>(source._hand);
            _drawPile = new List<Card>(source._drawPile);
            _discardPile = new List<Card>(source._discardPile);
        }

        private static int Median(IReadOnlyList<int> values)
        {
            if (values == null || values.Count == 0) return 0;
            var s = new List<int>(values);
            s.Sort();
            return s[s.Count / 2];
        }

        /// <summary>Restart this account from its initial config (fresh deck/hand/balance).</summary>
        public void Reset()
        {
            Balance = _config.InitialBalance;
            TurnsLeft = Math.Max(1, _config.Turns + _mods.TurnsDelta);
            Status = GameStatus.Playing;
            _discardsThisTurn = 0;
            _discardsThisAccount = 0;
            _usedStampMask = 0;   // stamps recharge every account — use them or waste them

            _hand.Clear();
            _discardPile.Clear();
            _drawPile.Clear();
            foreach (int v in _config.DeckValues)
                _drawPile.Add(new Card(v));

            // Deterministic opening hand: the first HandSize cards (draw order no
            // longer matters — draws are chosen by pool, not sequence). Floor of 2 so
            // no core combo (e.g. a Hand -2 core on the default 3) drops a first-timer
            // to a single card, which reads as a broken board.
            int handSize = Math.Max(2, _config.HandSize + _mods.HandSizeDelta);
            for (int i = 0; i < handSize && _drawPile.Count > 0; i++)
            {
                _hand.Add(_drawPile[0]);
                _drawPile.RemoveAt(0);
            }
        }

        /// <summary>Deep copy for tree search (<see cref="AccountSolver"/>).</summary>
        public GameSession Clone() => new GameSession(this);

        /// <summary>
        /// Resolve what playing the hand card at <paramref name="handIndex"/> would do,
        /// optionally under <paramref name="stamp"/>, without mutating anything. Mirrors
        /// the order in <see cref="PlayCard(int,DrawMode,bool,StampDefinition)"/>:
        /// auto-deduct, then the landing check, and only then interest — so a winning
        /// card never shows interest it would not actually pay.
        ///
        /// This is how the board answers "what would this stamp do to this card", so it
        /// has to agree with the real play exactly; a test pins the two together over
        /// generated accounts.
        /// </summary>
        public PlayPreview PreviewPlay(int handIndex, StampDefinition stamp = null)
        {
            if (Status != GameStatus.Playing || handIndex < 0 || handIndex >= _hand.Count)
                return new PlayPreview(PlayOutcome.Continue, Balance, 0);

            int after = Balance - EffectiveValue(handIndex, stamp);
            if (TurnsLeft == 1 && _mods.LastTurnAutoDeduct > 0)
                after -= _mods.LastTurnAutoDeduct;

            if (after >= _bandLow && after <= _bandHigh)
                return new PlayPreview(PlayOutcome.Win, after, 0);
            if (after < _bandLow)
                return new PlayPreview(PlayOutcome.Overshoot, after, 0);

            // Waived turns show no interest, or the preview would promise a charge the
            // play never makes — and the preview is the thing the player decides on.
            int interest = InterestIsWaived
                ? 0
                : (int)Math.Ceiling(after * _config.InterestRate * _mods.InterestRateMul);
            if (interest < 0) interest = 0;

            PlayOutcome outcome = TurnsLeft - 1 <= 0 ? PlayOutcome.OutOfTurns : PlayOutcome.Continue;
            return new PlayPreview(outcome, after + interest, interest);
        }

        /// <summary>Play the card at <paramref name="handIndex"/> (draw steer defaults to Random).</summary>
        public bool PlayCard(int handIndex) => PlayCard(handIndex, DrawMode.Random, false);

        /// <summary>
        /// Play the card at <paramref name="handIndex"/>: subtract it, resolve the turn
        /// (win/overshoot → interest → countdown), then draw the next card under
        /// <paramref name="drawMode"/>. When <paramref name="deterministicDraw"/> is
        /// set (solver), the extreme of the steered pool is drawn instead of a random one.
        /// </summary>
        public bool PlayCard(int handIndex, DrawMode drawMode, bool deterministicDraw = false,
                             StampDefinition stamp = null)
        {
            if (Status != GameStatus.Playing) return false;
            if (handIndex < 0 || handIndex >= _hand.Count) return false;

            // Resolve the stamp before the card leaves the hand — EffectiveValue reads it
            // by index, and spending the stamp must not happen if it turns out unusable.
            int spent = EffectiveValue(handIndex, stamp);
            if (CanUseStamp(stamp, handIndex))
                _usedStampMask |= 1 << IndexOfStamp(stamp);

            Card card = _hand[handIndex];
            _hand.RemoveAt(handIndex);
            _discardPile.Add(card);

            int before = Balance;
            Balance -= spent;
            CardSpent?.Invoke(new CardSpentInfo(card, before, Balance, spent));

            // Forced auto-deduction on the final turn (e.g. Standing Order).
            if (TurnsLeft == 1 && _mods.LastTurnAutoDeduct > 0)
                Balance -= _mods.LastTurnAutoDeduct;

            // Landing check happens BEFORE interest. Win band [WinLow, WinHigh].
            if (Balance >= _bandLow && Balance <= _bandHigh)
            {
                Status = GameStatus.Won;
                Won?.Invoke();
                return true;
            }

            if (Balance < _bandLow)
            {
                Status = GameStatus.LostOvershoot;
                Overshoot?.Invoke();
                Lost?.Invoke();
                return true;
            }

            ApplyInterest();
            AdvanceCountdown();
            if (Status != GameStatus.Playing)
                return true;

            _discardsThisTurn = 0; // a new turn begins
            DrawOne(drawMode, deterministicDraw);
            return true;
        }

        /// <summary>
        /// Discard a hand card and draw a replacement under <paramref name="drawMode"/>,
        /// without advancing the turn. Limited to once per turn and
        /// <see cref="MaxDiscardsPerAccount"/> per account. Returns false if not allowed.
        /// </summary>
        public bool DiscardCard(int handIndex, DrawMode drawMode)
        {
            if (!CanDiscard) return false;
            if (handIndex < 0 || handIndex >= _hand.Count) return false;

            _discardPile.Add(_hand[handIndex]);
            _hand.RemoveAt(handIndex);
            DrawOne(drawMode, false);

            _discardsThisTurn++;
            _discardsThisAccount++;
            return true;
        }

        /// <summary>
        /// Canonical signature of state for search memoization, as a 64-bit hash.
        /// Pile order does not matter (draws are chosen by pool, not sequence), so each
        /// pile is folded with a commutative multiset hash — which also means no sort
        /// and no temporary list.
        ///
        /// This allocates nothing: <see cref="AccountSolver"/> calls it once per node,
        /// and the string form it replaced cost a StringBuilder, three lists and three
        /// string.Joins every time, which is what forced the search onto a wall-clock
        /// budget (and cost the generator its seed determinism).
        ///
        /// Collisions prune a live branch, so they must stay negligible: over a 400k-node
        /// search the birthday probability against 2^64 is on the order of 1e-8.
        /// </summary>
        internal ulong StateHash()
        {
            ulong h = Mix((ulong)(uint)Balance * 0x9E3779B97F4A7C15UL
                          ^ (ulong)(uint)TurnsLeft * 0xC2B2AE3D27D4EB4FUL
                          ^ (ulong)(uint)(int)Status * 0x165667B19E3779F9UL);
            h ^= MultisetHash(_hand, 0x2545F4914F6CDD1DUL);
            h ^= MultisetHash(_drawPile, 0x9E3779B97F4A7C15UL);
            h ^= MultisetHash(_discardPile, 0xBF58476D1CE4E5B9UL);

            // Which stamps are still charged is part of the state. The solver never
            // presses one, so today this always folds in zero — it is here so a future
            // stamp-aware search cannot collide two states that differ only by what has
            // already been spent.
            h ^= Mix((ulong)(uint)_usedStampMask * 0x94D049BB133111EBUL);

            return h;
        }

        /// <summary>
        /// Order-independent hash of a pile: each card is mixed on its own, then summed.
        /// Summation is commutative, so two piles holding the same values agree however
        /// they are ordered — the property the old "sort, then join" produced by brute force.
        /// </summary>
        private static ulong MultisetHash(List<Card> cards, ulong salt)
        {
            ulong acc = 0;
            for (int i = 0; i < cards.Count; i++)
                acc += Mix((ulong)(uint)cards[i].Value * 0x9E3779B97F4A7C15UL + salt);
            return acc;
        }

        /// <summary>splitmix64 finalizer — cheap and avalanches well.</summary>
        private static ulong Mix(ulong x)
        {
            x ^= x >> 30; x *= 0xBF58476D1CE4E5B9UL;
            x ^= x >> 27; x *= 0x94D049BB133111EBUL;
            x ^= x >> 31;
            return x;
        }

        /// <summary>
        /// Whether this turn is inside an opening grace period (Revolving Credit's
        /// "Settle Up"). Derived from the countdown rather than counted, so it needs no
        /// state of its own — which keeps <see cref="Clone"/> and <see cref="StateHash"/>
        /// correct for free, and the solver sees exactly what the player will.
        /// </summary>
        private bool InterestIsWaived
        {
            get
            {
                if (_mods.SkipInterestTurns <= 0) return false;
                int total = Math.Max(1, _config.Turns + _mods.TurnsDelta);
                return (total - TurnsLeft) < _mods.SkipInterestTurns;
            }
        }

        private void ApplyInterest()
        {
            if (InterestIsWaived) return;
            int interest = (int)Math.Ceiling(Balance * _config.InterestRate * _mods.InterestRateMul);
            if (interest <= 0) return;

            int before = Balance;
            Balance += interest;
            InterestApplied?.Invoke(new InterestInfo(interest, before, Balance));
        }

        private void AdvanceCountdown()
        {
            TurnsLeft--;
            TurnCountChanged?.Invoke(TurnsLeft);

            if (TurnsLeft <= 0)
            {
                Status = GameStatus.LostTurns;
                Lost?.Invoke();
            }
        }

        private void DrawOne(DrawMode mode, bool deterministic)
        {
            if (_drawPile.Count == 0)
            {
                if (_discardPile.Count == 0) return; // deck depleted; hand shrinks
                _drawPile.AddRange(_discardPile);
                _discardPile.Clear();
            }

            int pick;
            if (deterministic)
            {
                // Solver: secure the extreme of the steer (Aggressive=highest, else lowest).
                pick = 0;
                for (int i = 1; i < _drawPile.Count; i++)
                {
                    if (mode == DrawMode.Aggressive)
                    {
                        if (_drawPile[i].Value > _drawPile[pick].Value) pick = i;
                    }
                    else if (_drawPile[i].Value < _drawPile[pick].Value) pick = i;
                }
            }
            else
            {
                // Game: random within the steered pool (falls back to full pile if empty).
                var pool = new List<int>(_drawPile.Count);
                for (int i = 0; i < _drawPile.Count; i++)
                {
                    int v = _drawPile[i].Value;
                    bool inPool = mode == DrawMode.Random
                        || (mode == DrawMode.Aggressive && v > _threshold)
                        || (mode == DrawMode.Defensive && v <= _threshold);
                    if (inPool) pool.Add(i);
                }
                if (pool.Count == 0)
                    for (int i = 0; i < _drawPile.Count; i++) pool.Add(i);
                pick = pool[_random.Next(pool.Count)];
            }

            _hand.Add(_drawPile[pick]);
            _drawPile.RemoveAt(pick);
        }
    }
}
