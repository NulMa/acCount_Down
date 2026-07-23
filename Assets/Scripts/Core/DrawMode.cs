namespace AccountDown.Core
{
    /// <summary>
    /// How the next card is drawn from the pile — the player's per-turn steer.
    /// Deterministic (not probabilistic): the draw is fully determined by the mode
    /// and the pile contents, so the game stays perfect-information and the solver
    /// can still guarantee a winning line exists.
    /// </summary>
    public enum DrawMode
    {
        /// <summary>No steer — draw from the whole pile (the default when the player takes no action).</summary>
        Random,
        /// <summary>Steer low — draw from cards at or below the deck median (safe, small steps).</summary>
        Defensive,
        /// <summary>Steer high — draw from cards above the deck median (aggressive, big steps).</summary>
        Aggressive,
    }
}
