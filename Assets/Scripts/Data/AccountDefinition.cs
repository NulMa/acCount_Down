using System.Collections.Generic;
using AccountDown.Core;
using UnityEngine;

namespace AccountDown.Data
{
    /// <summary>
    /// Authoring asset for one account (stage). Designers create these in the
    /// Editor so levels are hand-tuned to be solvable, instead of relying on the
    /// hardcoded inline defaults (see 기획서 §7 balance findings).
    /// </summary>
    [CreateAssetMenu(menuName = "acCount Down/Account", fileName = "Account")]
    public sealed class AccountDefinition : ScriptableObject
    {
        [Header("Identity")]
        public string displayName = "Account";
        [TextArea] public string flavor;

        [Header("Puzzle")]
        [Min(1)] public int initialBalance = 100;
        [Min(0f)] public float interestRate = 0.10f;
        [Min(1)] public int turns = 6;
        [Min(1)] public int handSize = 5;
        [Tooltip("Face values that make up the draw pile (a multiset of spend amounts).")]
        public int[] deckValues = { 7, 13, 20, 5, 11, 17, 3, 9, 25, 15, 8, 4 };

        [Tooltip("Off = deterministic, hand-authored puzzle (draw in listed order, solvability verifiable). On = shuffled roguelite variety.")]
        public bool shuffleDeck = false;

        /// <summary>Build the pure-C# config the engine consumes.</summary>
        public AccountConfig ToConfig()
        {
            return new AccountConfig(initialBalance, interestRate, turns, handSize, new List<int>(deckValues), shuffleDeck);
        }
    }
}
