namespace FootballManager.Domain.Transfers;

/// <summary>Buttons of the offer panel that send nothing to the other club.</summary>
public enum OfferPanelButton
{
    /// <summary>"Foreslå vilkår": fills the panel in with what the selling club demands.</summary>
    SuggestTerms,

    /// <summary>"Bruk Jonssons forslag" (the director of football's name): fills in his suggestion.</summary>
    UseDirectorSuggestion,

    /// <summary>"Gå tilbake": closes the panel without sending.</summary>
    Close
}
