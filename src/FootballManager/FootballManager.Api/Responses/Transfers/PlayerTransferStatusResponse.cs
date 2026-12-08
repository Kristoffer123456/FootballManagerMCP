namespace FootballManager.Api.Responses.Transfers;

public class PlayerTransferStatusResponse
{
    public int PlayerId { get; set; }
    public required string Name { get; set; }
    public string? Club { get; set; }

    /// <summary>His transfer status at his club, e.g. "Ikke valgt".</summary>
    public string? ClubTransferStatus { get; set; }

    public string? Wage { get; set; }
    public string? ValueRange { get; set; }
    public int? ActiveOffers { get; set; }
    public string? RecentOfferType { get; set; }
    public bool? CanMakeOffer { get; set; }
    public bool? CanBeOfferedContract { get; set; }

    /// <summary>Whether his contract talks begin with promises he wants agreed first.</summary>
    public bool? RequiresPromises { get; set; }

    public List<TransferInterestResponse> Interest { get; set; } = [];

    /// <summary>The user's club's offers for him under way.</summary>
    public List<TransferNegotiationResponse> Negotiations { get; set; } = [];

    /// <summary>The recruitment entries his menu offers now.</summary>
    public List<string> MenuActions { get; set; } = [];

    public List<string> Notes { get; set; } = [];
}
