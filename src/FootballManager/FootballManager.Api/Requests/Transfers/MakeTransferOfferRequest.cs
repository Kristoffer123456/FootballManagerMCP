namespace FootballManager.Api.Requests.Transfers;

public class MakeTransferOfferRequest
{
    /// <summary>The player's FM id.</summary>
    public int PlayerId { get; set; }

    /// <summary>The fee offered, in the game's currency units (e.g. 5000000 for kr 5 mill).</summary>
    public long Fee { get; set; }
}
