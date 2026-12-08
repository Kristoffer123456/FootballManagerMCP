namespace FootballManager.Domain.Transfers;

/// <summary>Which terms a transfer offer goes with, all set in the game's offer panel.</summary>
public enum OfferTerms
{
    /// <summary>The fee asked for, moved to with the panel's +/− buttons; the other terms as the panel starts them.</summary>
    Fee,

    /// <summary>
    /// The director of football's suggestion, as his button in the panel fills it in ("Bruk Jonssons forslag"): fee,
    /// instalments and clauses.
    /// </summary>
    DirectorSuggestion,

    /// <summary>
    /// What the selling club demands, as the panel's "Foreslå vilkår" button fills it in: fee, instalments and clauses.
    /// </summary>
    ClubDemands
}
