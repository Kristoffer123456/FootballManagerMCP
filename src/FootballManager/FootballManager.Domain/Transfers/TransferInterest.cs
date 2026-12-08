namespace FootballManager.Domain.Transfers;

/// <summary>One club after a player, as his transfer interest list shows it; "-" where the game has nothing.</summary>
public class TransferInterest
{
    public string? Club { get; set; }

    /// <summary>How the club is after him, e.g. "Aktiv interesse".</summary>
    public string? Interest { get; set; }

    /// <summary>The kind of offer it made, e.g. "Overgang", or "-" for none.</summary>
    public string? OfferType { get; set; }

    public string? Date { get; set; }

    /// <summary>What its offer would cost in all, or "-".</summary>
    public string? Cost { get; set; }
}
