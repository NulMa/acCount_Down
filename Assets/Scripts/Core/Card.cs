namespace AccountDown.Core
{
    /// <summary>
    /// A spend card. <see cref="Value"/> is a positive amount that is
    /// subtracted from the account balance when the card is played.
    /// Immutable value type — the deck is a multiset of these.
    /// </summary>
    public readonly struct Card
    {
        /// <summary>Positive amount removed from the balance when played.</summary>
        public readonly int Value;

        public Card(int value)
        {
            Value = value;
        }

        public override string ToString() => $"-{Value}";
    }
}
