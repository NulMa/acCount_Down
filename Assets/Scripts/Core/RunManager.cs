using System;
using System.Collections.Generic;

namespace AccountDown.Core
{
    /// <summary>
    /// Drives a roguelite run: a master seed deterministically yields a sequence
    /// of solver-verified accounts of rising difficulty. Winning advances; losing
    /// restarts under a *new* seed (fresh, still guaranteed-clearable run).
    ///
    /// Holds the equipped-item loadout so each account is generated solvable *with
    /// that build* (the fairness gate), and schedules the between-account nodes
    /// (events after accounts 1 &amp; 3, item picks after 2 &amp; 4).
    /// </summary>
    public sealed class RunManager
    {
        /// <summary>
        /// Stamp slots the run can hold at once. The cap is the point: unlimited pickups
        /// would be collecting, not building — it is deciding what to drop that gives a
        /// run its shape (Docs/도장_시스템_설계.md §2.4).
        /// </summary>
        public const int MaxStamps = 3;

        private int _masterSeed;
        private readonly List<ItemDefinition> _items = new List<ItemDefinition>();
        private readonly List<StampDefinition> _stamps = new List<StampDefinition>();

        /// <summary>
        /// Interest weight an event pressed onto the whole remaining run (Guarantor).
        /// Multiplicative — see <see cref="EventChoice.PersistentInterestMul"/>.
        /// </summary>
        private double _persistentInterestMul = 1.0;

        /// <summary>
        /// Event ids already shown this run. The design calls for drawing the run's two
        /// events without repeats, and the pool is small enough that a repeat is likely
        /// and reads as the game running out of things to say.
        /// </summary>
        private readonly List<string> _seenEvents = new List<string>();

        // One-shot event effects queued for a specific upcoming account.
        private int _pendingForIndex = -1;
        private double _pendingBalanceMul = 1.0;
        private int _pendingBalanceDelta = 0;
        private ItemModifiers _pendingMods;

        public int AccountIndex { get; private set; }
        public int AccountsPerRun { get; }
        public int AccountsPerAudit { get; }
        public int MasterSeed => _masterSeed;

        /// <summary>How many audits the run is split into (each is <see cref="AccountsPerAudit"/> accounts).</summary>
        public int AuditsPerRun => AccountsPerRun / AccountsPerAudit;

        /// <summary>0-based audit the current account belongs to (0 = "1st Audit").</summary>
        public int CurrentAudit => AccountIndex / AccountsPerAudit;

        /// <summary>0-based position of the current account within its audit.</summary>
        public int PosInAudit => AccountIndex % AccountsPerAudit;

        /// <summary>1-based account within the current audit, for the "n/5" label.</summary>
        public int AccountInAudit => PosInAudit + 1;

        /// <summary>"1st" / "2nd" / "3rd" ... for the current audit.</summary>
        public string AuditOrdinal => Ordinal(CurrentAudit + 1);

        /// <summary>The just-won account is the last of its audit (an audit boundary).</summary>
        public bool AtAuditEnd => PosInAudit == AccountsPerAudit - 1;

        /// <summary>1-based position shown to the player.</summary>
        public int AccountNumber => AccountIndex + 1;

        /// <summary>True once every account in the run has been cleared.</summary>
        public bool RunComplete => AccountIndex >= AccountsPerRun;

        /// <summary>The equipped items (the build).</summary>
        public IReadOnlyList<ItemDefinition> Items => _items;

        /// <summary>
        /// Aggregated deterministic modifiers from the equipped items, carrying any
        /// run-long interest weight an event has attached.
        /// </summary>
        public ItemModifiers Loadout
        {
            get
            {
                ItemModifiers m = ItemModifiers.From(_items);
                m.InterestRateMul *= _persistentInterestMul;

                // A gambling core settles here, which is what makes it safe: this is the
                // loadout the generator verifies the account against, so whichever way
                // the coin fell is a fact before the account exists. Additively, matching
                // how every other interest core stacks.
                foreach (ItemDefinition it in _items)
                    if (it.IsCoinFlip)
                        m.InterestRateMul += (CoinFlipWon(it) ? it.CoinFlipGoodMul : it.CoinFlipBadMul) - 1.0;

                // Ascension rides along with the build, so the generator verifies every
                // account under it — a harder ladder still cannot produce a dead run.
                return m.Plus(Ascension.ModifiersFor(AscensionLevel));
            }
        }

        /// <summary>
        /// Which way <paramref name="item"/>'s coin fell for the current account.
        ///
        /// A pure function of the run seed, the account, and the core's stable position —
        /// so <see cref="Loadout"/> stays a property that answers the same thing however
        /// many times it is read, and a resumed run re-rolls the same accounts. Nothing
        /// about the flip is stored, which is why <see cref="RunSnapshot"/> gained no
        /// field for it.
        /// </summary>
        public bool CoinFlipWon(ItemDefinition item)
        {
            if (item == null || !item.IsCoinFlip) return false;
            int stream = Combine(_masterSeed, 3000 + AccountIndex * 32 + ItemLibrary.IndexOf(item));
            return (new Random(stream).Next(2) == 0);
        }

        /// <summary>
        /// Difficulty tier this run is being played at. Fixed for the run's lifetime —
        /// it is chosen before the first account and shapes every one of them.
        /// </summary>
        public int AscensionLevel { get; private set; }

        public RunManager(int masterSeed, int auditsPerRun = 3, int accountsPerAudit = 5,
                          int ascension = Ascension.None)
        {
            _masterSeed = masterSeed;
            AscensionLevel = Ascension.Clamp(ascension);
            if (auditsPerRun < 1) auditsPerRun = 1;
            if (accountsPerAudit < 1) accountsPerAudit = 1;
            AccountsPerAudit = accountsPerAudit;
            AccountsPerRun = auditsPerRun * accountsPerAudit;
            AccountIndex = 0;
        }

        /// <summary>
        /// Reduce the run to a storable snapshot. Accounts are not stored: they are a
        /// pure function of the master seed and the index, so replaying the seed
        /// rebuilds them exactly.
        /// </summary>
        public RunSnapshot Capture()
        {
            var snap = new RunSnapshot
            {
                MasterSeed = _masterSeed,
                AccountIndex = AccountIndex,
                AuditsPerRun = AuditsPerRun,
                AccountsPerAudit = AccountsPerAudit,
                PendingForIndex = _pendingForIndex,
                PendingBalanceMul = _pendingBalanceMul,
                PendingBalanceDelta = _pendingBalanceDelta,
            };

            var ids = new string[_items.Count];
            for (int i = 0; i < _items.Count; i++) ids[i] = _items[i].Id;
            snap.ItemIds = ids;

            var stampIds = new string[_stamps.Count];
            for (int i = 0; i < _stamps.Count; i++) stampIds[i] = _stamps[i].Id;
            snap.StampIds = stampIds;

            snap.AscensionLevel = AscensionLevel;
            snap.SeenEventIds = _seenEvents.ToArray();
            snap.PersistentInterestMul = _persistentInterestMul;

            if (_pendingMods != null)
            {
                snap.HasPendingMods = true;
                snap.PendingWinLow = _pendingMods.WinLow;
                snap.PendingWinHigh = _pendingMods.WinHigh;
                snap.PendingHandSizeDelta = _pendingMods.HandSizeDelta;
                snap.PendingTurnsDelta = _pendingMods.TurnsDelta;
                snap.PendingInterestRateMul = _pendingMods.InterestRateMul;
                snap.PendingLastTurnAutoDeduct = _pendingMods.LastTurnAutoDeduct;
            }

            return snap;
        }

        /// <summary>
        /// Rebuild a run from <see cref="Capture"/>. Returns null for a snapshot that
        /// fails <see cref="RunSnapshot.IsValid"/>, so a corrupt or stale save sends the
        /// player to a fresh run instead of a malformed one. Ids that no longer name a
        /// core (removed in a patch) are skipped rather than treated as an error.
        /// </summary>
        public static RunManager FromSnapshot(RunSnapshot snap)
        {
            if (snap == null || !snap.IsValid()) return null;

            var run = new RunManager(snap.MasterSeed, snap.AuditsPerRun, snap.AccountsPerAudit,
                                     snap.AscensionLevel);
            run.AccountIndex = snap.AccountIndex;

            if (snap.ItemIds != null)
                foreach (string id in snap.ItemIds)
                {
                    ItemDefinition item = ItemLibrary.ById(id);
                    if (item != null) run._items.Add(item);
                }

            if (snap.StampIds != null)
                foreach (string id in snap.StampIds)
                {
                    StampDefinition stamp = StampLibrary.ById(id);
                    // Same tolerance as cores: a stamp cut in a patch is dropped rather
                    // than failing the load. The cap is honoured so a hand-edited save
                    // cannot restore a run with more slots than the game allows.
                    if (stamp != null && run._stamps.Count < run.StampSlots) run._stamps.Add(stamp);
                }

            if (snap.SeenEventIds != null)
                foreach (string id in snap.SeenEventIds)
                    if (EventLibrary.ById(id) != null) run._seenEvents.Add(id);

            run._persistentInterestMul = snap.PersistentInterestMul;

            run._pendingForIndex = snap.PendingForIndex;
            run._pendingBalanceMul = snap.PendingBalanceMul;
            run._pendingBalanceDelta = snap.PendingBalanceDelta;
            run._pendingMods = snap.HasPendingMods
                ? new ItemModifiers
                {
                    WinLow = snap.PendingWinLow,
                    WinHigh = snap.PendingWinHigh,
                    HandSizeDelta = snap.PendingHandSizeDelta,
                    TurnsDelta = snap.PendingTurnsDelta,
                    InterestRateMul = snap.PendingInterestRateMul,
                    LastTurnAutoDeduct = snap.PendingLastTurnAutoDeduct,
                }
                : null;

            return run;
        }

        private static string Ordinal(int n)
        {
            if (n % 100 is >= 11 and <= 13) return n + "th";
            switch (n % 10)
            {
                case 1: return n + "st";
                case 2: return n + "nd";
                case 3: return n + "rd";
                default: return n + "th";
            }
        }

        /// <summary>
        /// Build the current account — solvable under the equipped loadout, and
        /// under any one-shot event effect queued for this account.
        /// </summary>
        /// <summary>
        /// The rules the account being played right now actually runs under: the build,
        /// plus any one-shot event effect queued for this account.
        ///
        /// **Use this, not <see cref="Loadout"/>, to build a <see cref="GameSession"/>.**
        /// Loadout is the run's standing build and knows nothing about a pending event.
        /// Generating against one set and playing under another is the fairness gate
        /// certifying help the player never receives — an account verified with an
        /// opening interest waiver and then played without one can simply be unwinnable.
        /// </summary>
        public ItemModifiers CurrentMods =>
            _pendingForIndex == AccountIndex ? Loadout.Plus(_pendingMods) : Loadout;

        public AccountConfig CurrentAccount()
        {
            int seed = Combine(_masterSeed, AccountIndex);
            ItemModifiers mods = CurrentMods;
            double balMul = 1.0;
            int balDelta = 0;
            if (_pendingForIndex == AccountIndex)
            {
                balMul = _pendingBalanceMul;
                balDelta = _pendingBalanceDelta;
            }
            // Difficulty rises within an audit and again across audits, so each audit
            // replays a warm-up→puzzle ramp while later audits sit higher overall.
            //
            // This used to be capped at 5 because generation cost exploded with tier —
            // tier 8 took ~2s in the worst case, which froze the account load. The
            // solver's admissible reach bound (T-03) cut that to ~18ms, so the cap no
            // longer has to fight the ramp: a standard 3x5 run now reaches tier 8, and
            // the late accounts are actually harder than the early ones.
            //
            // The remaining ceiling is a safety rail for unusual run shapes, not a
            // performance workaround. It sits at 10 because cost still grows sharply
            // above the run's own maximum: tier 8 is ~18ms worst case, tier 10 ~39ms,
            // tier 11 ~118ms. The rail belongs where it cannot itself cause a hitch.
            int tier = Math.Min(PosInAudit + CurrentAudit * 2, 10);

            // Stamps go in so the deck is guaranteed to hold something each of them can
            // be pressed onto. They are part of the saved run, so this keeps generation a
            // pure function of state that survives a save.
            return AccountGenerator.Generate(seed, tier, mods, balMul, balDelta, _stamps);
        }

        /// <summary>
        /// An audit boundary carries an event then an item (the run start carries an
        /// item only). Not the final audit's end, which is the run's end.
        /// </summary>
        public bool BoundaryHasEvent => AtAuditEnd && CurrentAudit < AuditsPerRun - 1;

        /// <summary>
        /// A deterministic offer of up to <paramref name="count"/> distinct items not
        /// already owned, for the current item node.
        /// </summary>
        public IReadOnlyList<ItemDefinition> OfferItems(int count)
        {
            var pool = new List<ItemDefinition>();
            foreach (ItemDefinition it in ItemLibrary.Offerable)
            {
                // The gamble is never "owned", so Owns can't keep it off the table. It
                // belongs there only while there is still something to win — an envelope
                // offered over an empty pool is a pick that does nothing.
                if (it.ResolvesToRandomItem) { if (UnownedCount() > 1) pool.Add(it); continue; }
                if (!Owns(it)) pool.Add(it);
            }

            var rng = new Random(Combine(_masterSeed, 1000 + AccountIndex));
            for (int i = pool.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (pool[i], pool[j]) = (pool[j], pool[i]);
            }

            int n = Math.Min(count, pool.Count);
            return pool.GetRange(0, n);
        }

        private bool Owns(ItemDefinition item)
        {
            foreach (ItemDefinition it in _items)
                if (it.Id == item.Id) return true;
            return false;
        }

        private int UnownedCount()
        {
            int n = 0;
            foreach (ItemDefinition it in ItemLibrary.All)
                if (!Owns(it)) n++;
            return n;
        }

        /// <summary>
        /// Equip an item (extends the build for the rest of the run).
        ///
        /// A mystery envelope resolves here rather than being kept, so what lands in the
        /// build — and therefore in the save — is always a real core. The run needs no
        /// extra state to remember a roll it already spent.
        /// </summary>
        public void AddItem(ItemDefinition item)
        {
            if (item == null) return;
            if (item.ResolvesToRandomItem) item = RollMysteryItem();
            if (item != null) _items.Add(item);
        }

        /// <summary>
        /// The core a mystery envelope turns into, or null when the pool is exhausted.
        ///
        /// Derived from the run seed and the position it was opened at, so a resumed run
        /// re-rolls the same core. That is why the snapshot needs no new field: the roll
        /// is reproducible, and the core it produced was written into ItemIds anyway.
        /// </summary>
        private ItemDefinition RollMysteryItem()
        {
            var pool = new List<ItemDefinition>();
            foreach (ItemDefinition it in ItemLibrary.All)
                if (!Owns(it)) pool.Add(it);
            if (pool.Count == 0) return null;

            // A stream of its own — sharing the offer's would tie which core comes out to
            // where the envelope happened to sit on the table.
            var rng = new Random(Combine(_masterSeed, 2000 + AccountIndex));
            return pool[rng.Next(pool.Count)];
        }

        // ---- Stamps ----

        /// <summary>The stamps carried into each account, refreshed for every one of them.</summary>
        public IReadOnlyList<StampDefinition> Stamps => _stamps;

        /// <summary>
        /// Slots this run actually has. Ascension takes them away — the one difficulty
        /// lever that cannot reach account generation, since stamps are solver-exempt.
        /// </summary>
        public int StampSlots
        {
            get
            {
                int n = MaxStamps + Ascension.StampSlotDeltaFor(AscensionLevel);
                return n < 1 ? 1 : n;
            }
        }

        public bool StampSlotsFull => _stamps.Count >= StampSlots;

        public bool OwnsStamp(StampDefinition stamp)
        {
            if (stamp == null) return false;
            foreach (StampDefinition s in _stamps)
                if (s.Id == stamp.Id) return true;
            return false;
        }

        /// <summary>
        /// Take a stamp into a free slot. Returns false when the slots are full — the
        /// caller is then expected to offer a swap rather than silently drop the pickup.
        /// </summary>
        public bool AddStamp(StampDefinition stamp)
        {
            if (stamp == null || StampSlotsFull || OwnsStamp(stamp)) return false;
            _stamps.Add(stamp);
            return true;
        }

        /// <summary>Trade the stamp in <paramref name="slot"/> for a new one.</summary>
        public bool ReplaceStamp(int slot, StampDefinition stamp)
        {
            if (stamp == null || slot < 0 || slot >= _stamps.Count) return false;
            if (OwnsStamp(stamp)) return false;
            _stamps[slot] = stamp;
            return true;
        }

        /// <summary>Give up a stamp without taking one.</summary>
        public bool DropStamp(int slot)
        {
            if (slot < 0 || slot >= _stamps.Count) return false;
            _stamps.RemoveAt(slot);
            return true;
        }

        /// <summary>
        /// A deterministic offer of up to <paramref name="count"/> stamps the run does not
        /// already hold. Seeded off the account index like the item offer, so re-entering
        /// a node shows the same choice.
        /// </summary>
        public IReadOnlyList<StampDefinition> OfferStamps(int count)
        {
            var pool = new List<StampDefinition>();
            foreach (StampDefinition s in StampLibrary.All)
                if (!OwnsStamp(s)) pool.Add(s);

            var rng = new Random(Combine(_masterSeed, 3000 + AccountIndex));
            for (int i = pool.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (pool[i], pool[j]) = (pool[j], pool[i]);
            }

            int n = Math.Min(count, pool.Count);
            return pool.GetRange(0, n);
        }

        /// <summary>
        /// A deterministic event for the current event node, never one this run has
        /// already shown. Falls back to the full pool if every event has been seen, so a
        /// long-form run still gets something rather than nothing.
        /// </summary>
        public EventDefinition OfferEvent()
        {
            var pool = new List<EventDefinition>();
            foreach (EventDefinition e in EventLibrary.All)
                if (!_seenEvents.Contains(e.Id)) pool.Add(e);
            if (pool.Count == 0) pool.AddRange(EventLibrary.All);

            var rng = new Random(Combine(_masterSeed, 2000 + AccountIndex));
            return pool[rng.Next(pool.Count)];
        }

        /// <summary>
        /// Mark an event as shown so <see cref="OfferEvent"/> stops drawing it. Separate
        /// from OfferEvent because that has to stay repeatable — re-entering a node must
        /// show the same event, not consume a new one.
        /// </summary>
        public void MarkEventSeen(EventDefinition e)
        {
            if (e != null && !_seenEvents.Contains(e.Id)) _seenEvents.Add(e.Id);
        }

        /// <summary>
        /// Resolve an event choice: queue its one-shot effects onto the next account
        /// and grant any item now. Call before <see cref="Advance"/>.
        /// </summary>
        public void ApplyEventChoice(EventChoice choice)
        {
            if (choice == null) return;
            _pendingForIndex = AccountIndex + 1;
            _pendingBalanceMul = choice.BalanceMul;
            _pendingBalanceDelta = choice.BalanceDelta;
            _pendingMods = choice.NextAccountMods;
            // Rolling the error forward is just a balance delta the generator already
            // knows how to verify — the same road Hostile Deposit takes.
            if (choice.CarryLandingError) _pendingBalanceDelta += LastLandingError;

            if (choice.GrantRandomItem) AddItem(GrantableItem());

            // Pledging away a core. Deterministic pick off the same seed as everything
            // else, and a no-op on an empty build — the choice is still offered there,
            // because "I have nothing to put on the table" is a legitimate way to take it.
            if (choice.LoseRandomItem && _items.Count > 0)
            {
                var rng = new Random(Combine(_masterSeed, 4000 + AccountIndex));
                _items.RemoveAt(rng.Next(_items.Count));
            }

            if (choice.PersistentInterestMul > 0.0 && choice.PersistentInterestMul != 1.0)
                _persistentInterestMul *= choice.PersistentInterestMul;
        }

        /// <summary>
        /// A core an event may hand over, or null when the build already holds them all.
        ///
        /// Deterministic cores only. A grant is compensation for a branch the player took
        /// without knowing what was behind it, so what comes back has to be legible —
        /// paying run-long interest for the Guarantor's core and *then* discovering it
        /// re-rolls the interest every account is two surprises stacked on one stat. A
        /// gamble is something you choose off the table, not something handed to you.
        /// </summary>
        private ItemDefinition GrantableItem()
        {
            var pool = new List<ItemDefinition>();
            foreach (ItemDefinition it in ItemLibrary.All)
                if (!it.IsCoinFlip && !it.ResolvesToRandomItem && !Owns(it)) pool.Add(it);
            if (pool.Count == 0) return null;

            var rng = new Random(Combine(_masterSeed, 5000 + AccountIndex));
            return pool[rng.Next(pool.Count)];
        }

        /// <summary>
        /// What the last cleared account actually landed on. Zero on a default build:
        /// the win band is exact-zero until a core widens it, so there is nothing to
        /// carry. Only <see cref="EventChoice.CarryLandingError"/> reads it.
        /// </summary>
        public int LastLandingError { get; private set; }

        /// <summary>
        /// Tell the run where the account it just cleared came to rest. Called by the
        /// board on a win, before the boundary event is offered.
        ///
        /// Deliberately not saved: the run is only ever written to disk once an account
        /// loads, which is after the boundary has been resolved, so a resumed run has no
        /// pending carry to honour. If that ordering ever changes this becomes a value
        /// that has to survive, and the failure mode is quiet — a carry of zero.
        /// </summary>
        public void RecordLanding(int balance) => LastLandingError = balance;

        /// <summary>Advance to the next account. Call after the current account is won.</summary>
        public void Advance()
        {
            if (!RunComplete) AccountIndex++;
        }

        /// <summary>Restart the whole run under a new seed with a fresh build (roguelike retry).</summary>
        public void RestartRun(int newMasterSeed)
        {
            _masterSeed = newMasterSeed;
            AccountIndex = 0;
            _items.Clear();
            _stamps.Clear();
            _seenEvents.Clear();
            _persistentInterestMul = 1.0;
            _pendingForIndex = -1;
            _pendingBalanceMul = 1.0;
            _pendingBalanceDelta = 0;
            _pendingMods = null;
        }

        private static int Combine(int a, int b)
        {
            unchecked
            {
                uint h = (uint)a * 2654435761u;
                h ^= (uint)b + 0x9E3779B9u + (h << 6) + (h >> 2);
                return (int)h;
            }
        }
    }
}
