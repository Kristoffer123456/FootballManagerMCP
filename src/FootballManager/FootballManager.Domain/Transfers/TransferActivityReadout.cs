namespace FootballManager.Domain.Transfers;

/// <summary>What the game's transfer activity screen holds: its counts, the deals' values, and every player with an offer.</summary>
public class TransferActivityReadout
{
    public TransferOfferCounts Counts { get; set; } = new();

    /// <summary>What the club's bids would spend, guaranteed then potential, e.g. "R$0 (R$0)".</summary>
    public string? IncomingValue { get; set; }

    /// <summary>What the offers for the club's players would bring in, guaranteed then potential.</summary>
    public string? OutgoingValue { get; set; }

    public List<TransferActivityPlayer> Players { get; set; } = [];

    /// <summary>
    /// The user's club as the game names it, to tell an offer's direction by its buying and selling club: the screen's
    /// lists alone can't be trusted for it (FM27 27.1.1 listed the user's own bid in the outgoing list too). Null when
    /// unread.
    /// </summary>
    public string? UserClub { get; set; }
}
