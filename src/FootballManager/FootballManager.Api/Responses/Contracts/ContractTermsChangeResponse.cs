namespace FootballManager.Api.Responses.Contracts;

public class ContractTermsChangeResponse
{
    public int PlayerId { get; set; }
    public required string Name { get; set; }

    /// <summary>The terms were changed in the game; false for a dry run.</summary>
    public bool Applied { get; set; }

    public List<ContractTermChangeResponse> Changes { get; set; } = [];

    /// <summary>The talks after the change, or now for a dry run.</summary>
    public ContractTalksResponse? Talks { get; set; }

    public List<string> Notes { get; set; } = [];
}

public class ContractTermChangeResponse
{
    /// <summary>wage, length, loyaltyBonus or agentFee; or a bonus or clause, by its label (e.g. "Assistbonus").</summary>
    public required string Term { get; set; }

    public string? Before { get; set; }
    public required string Requested { get; set; }

    /// <summary>What the game holds after the change; null for a dry run.</summary>
    public string? After { get; set; }

    /// <summary>The game holds what was asked for; false where its steps allow only an amount near it.</summary>
    public bool Reached { get; set; }

    public string? Note { get; set; }
}
