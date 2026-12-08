namespace FootballManager.Api.Responses.Transfers;

public class TransferInterestResponse
{
    public string? Club { get; set; }

    /// <summary>How the club is after him, e.g. "Aktiv interesse".</summary>
    public string? Interest { get; set; }

    public string? OfferType { get; set; }
    public string? Date { get; set; }
    public string? Cost { get; set; }
}
