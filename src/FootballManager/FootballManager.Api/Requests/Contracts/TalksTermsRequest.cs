namespace FootballManager.Api.Requests.Contracts;

/// <summary>The terms the user wants in the contract on the table; those left out stay as they are.</summary>
public class TalksTermsRequest
{
    /// <summary>
    /// A wage in the user's currency, for the period the save shows wages in (e.g. 340000 for "Kr 340 000 p/å", a year;
    /// 6500 for "£6,500 p/w", a week).
    /// </summary>
    public long? Wage { get; set; }

    /// <summary>One of the lengths get_contract_talks lists, whole or by its start, e.g. "3 år".</summary>
    public string? Length { get; set; }

    /// <summary>A loyalty bonus, in the user's currency.</summary>
    public long? LoyaltyBonus { get; set; }

    /// <summary>An agent fee, in the user's currency.</summary>
    public long? AgentFee { get; set; }

    /// <summary>The padlock on the wage: negotiable, partlyNegotiable or notNegotiable.</summary>
    public string? WageLock { get; set; }

    /// <summary>The padlock on the length: negotiable or notNegotiable.</summary>
    public string? LengthLock { get; set; }

    /// <summary>The padlock on the loyalty bonus.</summary>
    public string? LoyaltyBonusLock { get; set; }

    /// <summary>The padlock on the agent fee.</summary>
    public string? AgentFeeLock { get; set; }

    /// <summary>Bonuses and clauses to add, remove or change, in this order.</summary>
    public List<TalksAddOnRequest>? AddOns { get; set; }
}

/// <summary>One bonus or clause to add to the contract on the table, remove from it, or change in it.</summary>
public class TalksAddOnRequest
{
    /// <summary>
    /// As get_contract_talks shows it: one in the contract ("Kampbonus", "Lønn etter antall ligakamper: 10 kamper" where
    /// two share a name) or one it lists to add ("Assistbonus", "Målbonus på sesongbasis: 5 mål").
    /// </summary>
    public string? Name { get; set; }

    /// <summary>add, remove or change (the default).</summary>
    public string? Action { get; set; }

    /// <summary>Its amount, in the user's currency.</summary>
    public long? Amount { get; set; }

    /// <summary>Its condition, one the game offers for it, e.g. "15 %".</summary>
    public string? Condition { get; set; }

    /// <summary>Its padlock: negotiable, partlyNegotiable or notNegotiable.</summary>
    public string? Lock { get; set; }
}
