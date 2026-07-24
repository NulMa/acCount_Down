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
        private int _masterSeed;
        private readonly List<ItemDefinition> _items = new List<ItemDefinition>();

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

        /// <summary>Aggregated deterministic modifiers from the equipped items.</summary>
        public ItemModifiers Loadout => ItemModifiers.From(_items);

        public RunManager(int masterSeed, int auditsPerRun = 3, int accountsPerAudit = 5)
        {
            _masterSeed = masterSeed;
            if (auditsPerRun < 1) auditsPerRun = 1;
            if (accountsPerAudit < 1) accountsPerAudit = 1;
            AccountsPerAudit = accountsPerAudit;
            AccountsPerRun = auditsPerRun * accountsPerAudit;
            AccountIndex = 0;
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
        public AccountConfig CurrentAccount()
        {
            int seed = Combine(_masterSeed, AccountIndex);
            ItemModifiers mods = Loadout;
            double balMul = 1.0;
            int balDelta = 0;
            if (_pendingForIndex == AccountIndex)
            {
                mods = mods.Plus(_pendingMods);
                balMul = _pendingBalanceMul;
                balDelta = _pendingBalanceDelta;
            }
            // Difficulty rises within an audit and again across audits, so each audit
            // replays a warm-up→puzzle ramp while later audits sit higher overall.
            // Capped at 5: the solver's search explodes with tier (tier 6 is already
            // ~0.2s and worse under a heavy loadout), which would stutter account loads.
            int tier = Math.Min(PosInAudit + CurrentAudit * 2, 5);
            return AccountGenerator.Generate(seed, tier, mods, balMul, balDelta);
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
            foreach (ItemDefinition it in ItemLibrary.All)
                if (!Owns(it)) pool.Add(it);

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

        /// <summary>Equip an item (extends the build for the rest of the run).</summary>
        public void AddItem(ItemDefinition item)
        {
            if (item != null) _items.Add(item);
        }

        /// <summary>A deterministic event for the current event node.</summary>
        public EventDefinition OfferEvent()
        {
            var rng = new Random(Combine(_masterSeed, 2000 + AccountIndex));
            return EventLibrary.All[rng.Next(EventLibrary.All.Length)];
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
            if (choice.GrantRandomItem)
            {
                var offer = OfferItems(1);
                if (offer.Count > 0) AddItem(offer[0]);
            }
        }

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
