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
        public CardSpentInfo(Card card, int before, int after) { Card = card; BalanceBefore = before; BalanceAfter = after; }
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
        private readonly List<Card> _hand = new List<Card>();
        private readonly List<Card> _drawPile = new List<Card>();
        private readonly List<Card> _discardPile = new List<Card>();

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

        /// <summary>Compatibility hint: the first <paramref name="count"/> cards in the pile.</summary>
        public IReadOnlyList<Card> PeekUpcoming(int count)
        {
            var list = new List<Card>(count > 0 ? count : 0);
            for (int i = 0; i < _drawPile.Count && list.Count < count; i++)
                list.Add(_drawPile[i]);
            return list;
        }

        /// <summary>Value split between Defensive (&lt;=) and Aggressive (&gt;) draw pools — the deck median.</summary>
        public int DrawThreshold => _threshold;

        public int WinLow => _mods.WinLow;
        public int WinHigh => _mods.WinHigh;

        public int DiscardsLeftThisAccount => Math.Max(0, MaxDiscardsPerAccount - _discardsThisAccount);
        public bool CanDiscard => Status == GameStatus.Playing && _discardsThisTurn < 1
            && _discardsThisAccount < MaxDiscardsPerAccount && _hand.Count > 0;

        public int ProjectedInterest => (int)Math.Ceiling(Balance * _config.InterestRate * _mods.InterestRateMul);

        public bool IsOver => Status != GameStatus.Playing;

        public GameSession(AccountConfig config, IRandomSource random = null, ItemModifiers mods = null)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _random = random ?? new SystemRandomSource();
            _mods = mods ?? new ItemModifiers();
            _threshold = Median(_config.DeckValues);
            Reset();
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
        public GameSession Clone()
        {
            var c = new GameSession(_config, _random, _mods);
            c.Balance = Balance;
            c.TurnsLeft = TurnsLeft;
            c.Status = Status;
            c._discardsThisTurn = _discardsThisTurn;
            c._discardsThisAccount = _discardsThisAccount;
            c._hand.Clear(); c._hand.AddRange(_hand);
            c._drawPile.Clear(); c._drawPile.AddRange(_drawPile);
            c._discardPile.Clear(); c._discardPile.AddRange(_discardPile);
            return c;
        }

        /// <summary>
        /// Resolve what playing the hand card at <paramref name="handIndex"/> would do,
        /// without mutating anything. Mirrors the order in <see cref="PlayCard(int,DrawMode,bool)"/>:
        /// auto-deduct, then the landing check, and only then interest — so a winning
        /// card never shows interest it would not actually pay.
        /// </summary>
        public PlayPreview PreviewPlay(int handIndex)
        {
            if (Status != GameStatus.Playing || handIndex < 0 || handIndex >= _hand.Count)
                return new PlayPreview(PlayOutcome.Continue, Balance, 0);

            int after = Balance - _hand[handIndex].Value;
            if (TurnsLeft == 1 && _mods.LastTurnAutoDeduct > 0)
                after -= _mods.LastTurnAutoDeduct;

            if (after >= _mods.WinLow && after <= _mods.WinHigh)
                return new PlayPreview(PlayOutcome.Win, after, 0);
            if (after < _mods.WinLow)
                return new PlayPreview(PlayOutcome.Overshoot, after, 0);

            int interest = (int)Math.Ceiling(after * _config.InterestRate * _mods.InterestRateMul);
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
        public bool PlayCard(int handIndex, DrawMode drawMode, bool deterministicDraw = false)
        {
            if (Status != GameStatus.Playing) return false;
            if (handIndex < 0 || handIndex >= _hand.Count) return false;

            Card card = _hand[handIndex];
            _hand.RemoveAt(handIndex);
            _discardPile.Add(card);

            int before = Balance;
            Balance -= card.Value;
            CardSpent?.Invoke(new CardSpentInfo(card, before, Balance));

            // Forced auto-deduction on the final turn (e.g. Standing Order).
            if (TurnsLeft == 1 && _mods.LastTurnAutoDeduct > 0)
                Balance -= _mods.LastTurnAutoDeduct;

            // Landing check happens BEFORE interest. Win band [WinLow, WinHigh].
            if (Balance >= _mods.WinLow && Balance <= _mods.WinHigh)
            {
                Status = GameStatus.Won;
                Won?.Invoke();
                return true;
            }

            if (Balance < _mods.WinLow)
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
        /// Canonical signature of state for search memoization. Piles are sorted
        /// because draw order no longer matters (draws are chosen by pool).
        /// </summary>
        internal string StateSignature()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(Balance).Append('|').Append(TurnsLeft).Append('|').Append((int)Status).Append('|');
            sb.Append(SortedValues(_hand)).Append('|');
            sb.Append(SortedValues(_drawPile)).Append('|');
            sb.Append(SortedValues(_discardPile));
            return sb.ToString();
        }

        private static string SortedValues(List<Card> cards)
        {
            var v = new List<int>(cards.Count);
            foreach (Card c in cards) v.Add(c.Value);
            v.Sort();
            return string.Join(",", v);
        }

        private void ApplyInterest()
        {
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
