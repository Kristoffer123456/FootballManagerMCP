namespace FootballManager.Domain.Contracts;

/// <summary>
/// A player's contract talks with the user's club as the game holds them now, read on the player without opening the
/// talks: the promises he wants first, the contract terms, what his agent says and the agent's buttons. Where no talks
/// are under way the game shows what it would open with. Texts and money as the game shows them.
/// </summary>
public class ContractTalks
{
    public int PlayerId { get; set; }
    public required string Name { get; set; }

    /// <summary>
    /// Where the talks stand: Unwilling (he won't talk to the club now), Promises (the promises he wants agreed before
    /// the contract) or Contract (the contract terms).
    /// </summary>
    public ContractTalksStage Stage { get; set; }

    /// <summary>His contract talks begin with promises he wants agreed first (the game's pre-contract promises).</summary>
    public bool? RequiresPromises { get; set; }

    /// <summary>The promises are agreed and part of the contract on the table.</summary>
    public bool? PromisesAgreed { get; set; }

    /// <summary>Whether he is willing to talk to the club now.</summary>
    public bool? Willing { get; set; }

    /// <summary>What the game says about his willingness, e.g. why he won't talk.</summary>
    public string? Willingness { get; set; }

    /// <summary>The promises stage: what his agent says and the buttons he gives the user.</summary>
    public ContractTalksAgent? PromisesAgent { get; set; }

    /// <summary>The playing time the promises set, e.g. "Viktig spiller", or "Ingen valgt".</summary>
    public string? PlayingTime { get; set; }

    /// <summary>The promises on the table.</summary>
    public List<ContractPromise> Promises { get; set; } = [];

    /// <summary>Promises the club may still add.</summary>
    public List<string> PromisesCanAdd { get; set; } = [];

    /// <summary>The contract stage: what his agent says and the buttons he gives the user.</summary>
    public ContractTalksAgent? ContractAgent { get; set; }

    /// <summary>The contract on the table.</summary>
    public ContractTerms? Terms { get; set; }

    public List<string> Notes { get; set; } = [];
}

public enum ContractTalksStage
{
    Unwilling,
    Promises,
    Contract
}

/// <summary>An agent's side of one stage of the talks.</summary>
public class ContractTalksAgent
{
    /// <summary>The talk so far, oldest first.</summary>
    public List<ContractTalksLine> Lines { get; set; } = [];

    /// <summary>The buttons the agent gives the user now.</summary>
    public List<ContractTalksAction> Actions { get; set; } = [];

    /// <summary>How much patience he has left, 0 to 100.</summary>
    public int? Patience { get; set; }
}

/// <summary>One line of the talk.</summary>
public class ContractTalksLine
{
    /// <summary>The user's manager said it (his choice of button); otherwise the agent.</summary>
    public bool FromManager { get; set; }

    public required string Text { get; set; }
}

/// <summary>One of the agent's buttons.</summary>
public class ContractTalksAction
{
    /// <summary>The button's label, e.g. "Sluttfør avtale".</summary>
    public required string Title { get; set; }

    public bool Enabled { get; set; }

    /// <summary>The button the game recommends.</summary>
    public bool Recommended { get; set; }

    /// <summary>It ends the talks (cancels them).</summary>
    public bool EndsTalks { get; set; }

    /// <summary>What the game asks the user to confirm before it runs, when it asks.</summary>
    public string? Confirmation { get; set; }
}

/// <summary>A promise on the table.</summary>
public class ContractPromise
{
    public required string Name { get; set; }

    /// <summary>What it is set to, e.g. "Kjemp om å vinne en hjemlig cup i 2029", or "Ingen valgt".</summary>
    public string? Value { get; set; }

    /// <summary>It needs a value to be set.</summary>
    public bool RequiresValue { get; set; }

    /// <summary>What the game adds about it, e.g. the position and role he wants.</summary>
    public string? Notes { get; set; }

    public bool CanBeRemoved { get; set; }

    /// <summary>The values it can be set to.</summary>
    public List<string> Options { get; set; } = [];
}

/// <summary>The contract on the table.</summary>
public class ContractTerms
{
    /// <summary>The wage, e.g. "Kr 1 350 000 p/å".</summary>
    public string? Wage { get; set; }

    /// <summary>The contract's length, e.g. "3 år (Sep 2028 - Des 2031)".</summary>
    public string? Length { get; set; }

    /// <summary>The lengths it can be set to.</summary>
    public List<string> LengthOptions { get; set; } = [];

    public string? LoyaltyBonus { get; set; }
    public string? AgentFee { get; set; }

    /// <summary>The bonuses and clauses in it.</summary>
    public List<ContractAddOn> AddOns { get; set; } = [];

    /// <summary>What the offer is worth a year, e.g. "Kr 1,3mill årlig".</summary>
    public string? AnnualValue { get; set; }

    /// <summary>Its share of the wage budget, e.g. "2 % av totalt Kr 57,5mill budsjett".</summary>
    public string? WageBudgetImpact { get; set; }

    /// <summary>Where the wage would rank in the squad, e.g. "11.".</summary>
    public string? WageRank { get; set; }

    /// <summary>The yearly wage rise in it, e.g. "(10 % årlig økning)"; empty for none.</summary>
    public string? YearlyWageRise { get; set; }

    /// <summary>The wage budget left, e.g. "Kr 12,1mill p/å".</summary>
    public string? RemainingWageBudget { get; set; }

    /// <summary>The squad's average wage for the playing time promised.</summary>
    public string? AverageWageForPlayingTime { get; set; }

    /// <summary>The game's summary of the deal: start, length, status, the agent's fee.</summary>
    public List<string> KeyInformation { get; set; } = [];

    /// <summary>Bonuses the club may add, "group: entry" where the game groups them.</summary>
    public List<string> BonusesCanAdd { get; set; } = [];

    /// <summary>Clauses the club may add, "group: entry" where the game groups them.</summary>
    public List<string> ClausesCanAdd { get; set; } = [];
}

/// <summary>A bonus or clause in the contract.</summary>
public class ContractAddOn
{
    public required string Name { get; set; }

    /// <summary>Its money, e.g. "Kr 77 500".</summary>
    public string? Value { get; set; }

    /// <summary>What it turns on, e.g. "10 mål", where it has a condition.</summary>
    public string? Condition { get; set; }

    public bool CanBeRemoved { get; set; }
}

/// <summary>One of the agent's buttons pressed in a player's contract talks, or what pressing it would do (a dry run).</summary>
public class ContractTalksPress
{
    public int PlayerId { get; set; }
    public required string Name { get; set; }

    /// <summary>The button, as the agent labels it, e.g. "Gjennomfør løfter".</summary>
    public required string Button { get; set; }

    /// <summary>The stage the button belongs to.</summary>
    public ContractTalksStage Stage { get; set; }

    /// <summary>The button was pressed in the game; false for a dry run.</summary>
    public bool Applied { get; set; }

    /// <summary>What the agent said after the press.</summary>
    public List<string> AgentReply { get; set; } = [];

    /// <summary>The talks as they stand: after the press, or now for a dry run.</summary>
    public ContractTalks? Talks { get; set; }

    public List<string> Notes { get; set; } = [];
}
