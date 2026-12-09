namespace FootballManager.Api.Requests.Contracts;

/// <summary>The terms the user wants in the contract on the table; those left out stay as they are.</summary>
public class TalksTermsRequest
{
    /// <summary>A wage per year, in the user's currency (e.g. 340000 for Kr 340 000 p/å).</summary>
    public long? Wage { get; set; }

    /// <summary>One of the lengths get_contract_talks lists, whole or by its start, e.g. "3 år".</summary>
    public string? Length { get; set; }

    /// <summary>A loyalty bonus, in the user's currency.</summary>
    public long? LoyaltyBonus { get; set; }

    /// <summary>An agent fee, in the user's currency.</summary>
    public long? AgentFee { get; set; }
}
