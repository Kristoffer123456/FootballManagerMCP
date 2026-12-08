namespace FootballManager.Domain.Transfers;

/// <summary>
/// Where a player stands in the transfer market, from the user's club's side, as the game holds him now: what his club
/// lists him as, who is after him, what the user's club may do, and the club's own offers for him under way. Texts as
/// the game shows them, in its display language and currency.
/// </summary>
public class PlayerTransferStatus
{
    public int PlayerId { get; set; }
    public required string Name { get; set; }

    /// <summary>The club holding his contract.</summary>
    public string? Club { get; set; }

    /// <summary>His transfer status at his club, e.g. "Ikke valgt" (not set) or the transfer list.</summary>
    public string? ClubTransferStatus { get; set; }

    /// <summary>His wage now, e.g. "Kr 120 000 - Kr 140 000 p/å" (a range where the club doesn't know it).</summary>
    public string? Wage { get; set; }

    /// <summary>The club's estimate of his value, e.g. "Kr 3,75mill - Kr 37mill".</summary>
    public string? ValueRange { get; set; }

    /// <summary>Offers for him under way from any club.</summary>
    public int? ActiveOffers { get; set; }

    /// <summary>The type of the latest offer made for him, e.g. "Overgang".</summary>
    public string? RecentOfferType { get; set; }

    /// <summary>Whether the game lets the user's club bid for him now.</summary>
    public bool? CanMakeOffer { get; set; }

    /// <summary>Whether the game lets the user's club offer him a contract now.</summary>
    public bool? CanBeOfferedContract { get; set; }

    /// <summary>Whether his contract talks begin with promises (playing time and the like) he wants agreed first.</summary>
    public bool? RequiresPromises { get; set; }

    /// <summary>The clubs after him and how: active interest, an offer, a rumour.</summary>
    public List<TransferInterest> Interest { get; set; } = [];

    /// <summary>The user's club's offers for him under way, as its transfer activity lists them.</summary>
    public List<TransferNegotiation> Negotiations { get; set; } = [];

    /// <summary>The recruitment entries his menu offers now, e.g. MakeOffer or WithdrawOffer.</summary>
    public List<string> MenuActions { get; set; } = [];

    public List<string> Notes { get; set; } = [];
}
