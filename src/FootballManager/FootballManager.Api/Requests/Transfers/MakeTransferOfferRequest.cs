using FootballManager.Domain.Transfers;

namespace FootballManager.Api.Requests.Transfers;

public class MakeTransferOfferRequest
{
    /// <summary>The player's FM id.</summary>
    public int PlayerId { get; set; }

    /// <summary>Fee (the default), DirectorSuggestion or ClubDemands.</summary>
    public OfferTerms? Terms { get; set; }

    /// <summary>With terms=Fee: the fee offered, in the game's currency units (e.g. 5000000 for kr 5 mill).</summary>
    public long? Fee { get; set; }

    /// <summary>
    /// With apply and terms other than Fee: the total cost the dry run returned (totalCost), unchanged; the offer goes
    /// only if the panel shows exactly that.
    /// </summary>
    public string? ExpectedTotal { get; set; }
}
