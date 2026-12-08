namespace FootballManager.Domain.Transfers;

/// <summary>One line of the offer panel's terms, as the game writes it, e.g. "Sum": "Kr 12mill | 12000000".</summary>
public class OfferTerm
{
    public required string Label { get; set; }

    /// <summary>What the line is set to: the texts of its row but the label, joined with " | "; null when it shows none.</summary>
    public string? Value { get; set; }
}
