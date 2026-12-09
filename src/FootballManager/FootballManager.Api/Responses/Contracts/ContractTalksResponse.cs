using FootballManager.Domain.Contracts;

namespace FootballManager.Api.Responses.Contracts;

public class ContractTalksResponse
{
    public int PlayerId { get; set; }
    public required string Name { get; set; }

    /// <summary>Unwilling, Promises or Contract.</summary>
    public ContractTalksStage Stage { get; set; }

    public bool? RequiresPromises { get; set; }
    public bool? PromisesAgreed { get; set; }
    public bool? Willing { get; set; }
    public string? Willingness { get; set; }
    public ContractTalksAgentResponse? PromisesAgent { get; set; }

    /// <summary>The playing time the promises set, e.g. "Viktig spiller".</summary>
    public string? PlayingTime { get; set; }

    public List<ContractPromiseResponse> Promises { get; set; } = [];
    public List<string> PromisesCanAdd { get; set; } = [];
    public ContractTalksAgentResponse? ContractAgent { get; set; }
    public ContractTermsResponse? Terms { get; set; }
    public List<string> Notes { get; set; } = [];
}

public class ContractTalksAgentResponse
{
    public List<ContractTalksLineResponse> Lines { get; set; } = [];
    public List<ContractTalksActionResponse> Actions { get; set; } = [];

    /// <summary>His patience left, 0 to 100.</summary>
    public int? Patience { get; set; }
}

public class ContractTalksLineResponse
{
    public bool FromManager { get; set; }
    public required string Text { get; set; }
}

public class ContractTalksActionResponse
{
    public required string Title { get; set; }
    public bool Enabled { get; set; }
    public bool Recommended { get; set; }
    public bool EndsTalks { get; set; }
    public string? Confirmation { get; set; }
}

public class ContractPromiseResponse
{
    public required string Name { get; set; }
    public string? Value { get; set; }
    public bool RequiresValue { get; set; }
    public string? Notes { get; set; }
    public bool CanBeRemoved { get; set; }
    public List<string> Options { get; set; } = [];
}

public class ContractTermsResponse
{
    public string? Wage { get; set; }
    public string? Length { get; set; }
    public List<string> LengthOptions { get; set; } = [];
    public string? LoyaltyBonus { get; set; }
    public string? AgentFee { get; set; }

    /// <summary>The padlock on each main term: Negotiable, PartlyNegotiable or NotNegotiable.</summary>
    public ContractTermLock? WageLock { get; set; }

    public ContractTermLock? LengthLock { get; set; }
    public ContractTermLock? LoyaltyBonusLock { get; set; }
    public ContractTermLock? AgentFeeLock { get; set; }
    public List<ContractAddOnResponse> AddOns { get; set; } = [];
    public string? AnnualValue { get; set; }
    public string? WageBudgetImpact { get; set; }
    public string? WageRank { get; set; }
    public string? YearlyWageRise { get; set; }
    public string? RemainingWageBudget { get; set; }
    public string? AverageWageForPlayingTime { get; set; }
    public List<string> KeyInformation { get; set; } = [];
    public List<string> BonusesCanAdd { get; set; } = [];
    public List<string> ClausesCanAdd { get; set; } = [];
}

public class ContractAddOnResponse
{
    public required string Name { get; set; }
    public string? Value { get; set; }
    public string? Condition { get; set; }
    public bool CanBeRemoved { get; set; }
    public ContractTermLock? Lock { get; set; }
}
