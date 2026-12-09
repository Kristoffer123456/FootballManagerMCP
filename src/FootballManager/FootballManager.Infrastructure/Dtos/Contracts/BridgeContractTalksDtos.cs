using System.Text.Json.Serialization;
using FootballManager.Infrastructure.Constants;

namespace FootballManager.Infrastructure.Dtos.Contracts;

/// <summary>The player's own fields the talks need, keyed by the game's property paths.</summary>
internal sealed class BridgeTalksPlayerDto
{
    [JsonPropertyName(GameConstants.UniqueId)]
    public int? Id { get; set; }

    [JsonPropertyName(GameConstants.Name)]
    public string? Name { get; set; }

    [JsonPropertyName(ContractTalksConstants.RequiresPromises)]
    public bool? RequiresPromises { get; set; }
}

/// <summary>The promises session, keyed by the game's property paths.</summary>
internal sealed class BridgePromisesSessionDto
{
    [JsonPropertyName(ContractTalksConstants.SpeakTo)]
    public BridgeTalksSpeakToDto? SpeakTo { get; set; }

    [JsonPropertyName(ContractTalksConstants.Patience)]
    public BridgePatienceDto? Patience { get; set; }

    [JsonPropertyName(ContractTalksConstants.Willing)]
    public bool? Willing { get; set; }

    [JsonPropertyName(ContractTalksConstants.Willingness)]
    public string? Willingness { get; set; }

    [JsonPropertyName(ContractTalksConstants.PlayingTime)]
    public BridgeShownValueDto? PlayingTime { get; set; }

    [JsonPropertyName(ContractTalksConstants.PromisesCanAdd)]
    public List<BridgeLabelDto?>? PromisesCanAdd { get; set; }
}

/// <summary>One promise on the table, keyed by the game's property paths.</summary>
internal sealed class BridgeTalksPromiseDto
{
    [JsonPropertyName(ContractTalksConstants.PromiseName)]
    public string? Name { get; set; }

    [JsonPropertyName(ContractTalksConstants.PromiseValue)]
    public BridgeShownValueDto? Value { get; set; }

    [JsonPropertyName(ContractTalksConstants.PromiseOptions)]
    public List<BridgeLabelDto?>? Options { get; set; }

    [JsonPropertyName(ContractTalksConstants.PromiseRequiresValue)]
    public bool? RequiresValue { get; set; }

    [JsonPropertyName(ContractTalksConstants.PromiseNotes)]
    public string? Notes { get; set; }

    [JsonPropertyName(ContractTalksConstants.PromiseCanBeRemoved)]
    public bool? CanBeRemoved { get; set; }
}

/// <summary>The contract session, keyed by the game's property paths.</summary>
internal sealed class BridgeContractSessionDto
{
    [JsonPropertyName(ContractTalksConstants.SpeakTo)]
    public BridgeTalksSpeakToDto? SpeakTo { get; set; }

    [JsonPropertyName(ContractTalksConstants.Patience)]
    public BridgePatienceDto? Patience { get; set; }

    [JsonPropertyName(ContractTalksConstants.PromisesAgreed)]
    public bool? PromisesAgreed { get; set; }

    [JsonPropertyName(ContractTalksConstants.Wage)]
    public BridgeShownValueDto? Wage { get; set; }

    [JsonPropertyName(ContractTalksConstants.Length)]
    public BridgeShownValueDto? Length { get; set; }

    [JsonPropertyName(ContractTalksConstants.LengthComponent)]
    public BridgeComponentDto? LengthComponent { get; set; }

    [JsonPropertyName(ContractTalksConstants.LoyaltyBonus)]
    public BridgeShownValueDto? LoyaltyBonus { get; set; }

    [JsonPropertyName(ContractTalksConstants.AgentFee)]
    public BridgeShownValueDto? AgentFee { get; set; }

    [JsonPropertyName(ContractTalksConstants.AnnualValue)]
    public string? AnnualValue { get; set; }

    [JsonPropertyName(ContractTalksConstants.WageBudgetImpact)]
    public string? WageBudgetImpact { get; set; }

    [JsonPropertyName(ContractTalksConstants.WageRank)]
    public string? WageRank { get; set; }

    [JsonPropertyName(ContractTalksConstants.YearlyWageRise)]
    public string? YearlyWageRise { get; set; }

    [JsonPropertyName(ContractTalksConstants.RemainingWageBudget)]
    public string? RemainingWageBudget { get; set; }

    [JsonPropertyName(ContractTalksConstants.AverageWageForPlayingTime)]
    public string? AverageWageForPlayingTime { get; set; }

    [JsonPropertyName(ContractTalksConstants.KeyInformation)]
    public List<string?>? KeyInformation { get; set; }

    [JsonPropertyName(ContractTalksConstants.BonusesCanAdd)]
    public List<BridgeLabelDto?>? BonusesCanAdd { get; set; }

    [JsonPropertyName(ContractTalksConstants.ClausesCanAdd)]
    public List<BridgeLabelDto?>? ClausesCanAdd { get; set; }

    [JsonPropertyName(ContractTalksConstants.WageLock)]
    public int? WageLock { get; set; }

    [JsonPropertyName(ContractTalksConstants.LengthLock)]
    public int? LengthLock { get; set; }

    [JsonPropertyName(ContractTalksConstants.LoyaltyBonusLock)]
    public int? LoyaltyBonusLock { get; set; }

    [JsonPropertyName(ContractTalksConstants.AgentFeeLock)]
    public int? AgentFeeLock { get; set; }
}

/// <summary>A bonus or clause in the contract, keyed by the game's property paths.</summary>
internal sealed class BridgeAddOnDto
{
    [JsonPropertyName(ContractTalksConstants.AddOnName)]
    public string? Name { get; set; }

    [JsonPropertyName(ContractTalksConstants.AddOnCash)]
    public BridgeShownValueDto? Cash { get; set; }

    [JsonPropertyName(ContractTalksConstants.AddOnNumber)]
    public BridgeShownValueDto? Number { get; set; }

    [JsonPropertyName(ContractTalksConstants.AddOnCanBeRemoved)]
    public bool? CanBeRemoved { get; set; }

    [JsonPropertyName(ContractTalksConstants.AddOnLock)]
    public int? Lock { get; set; }
}

/// <summary>A value as the game shows it; its raw value is left out (a number or a record, depending on the field).</summary>
internal sealed class BridgeShownValueDto
{
    public string? DisplayValue { get; set; }
}

/// <summary>
/// A dropdown entry: its label, whether it's greyed out and why; entries after a separator come wrapped in RowData, a
/// group's entries in ChildList. Its raw value is left out (a number or a record, depending on the list).
/// </summary>
internal sealed class BridgeLabelDto
{
    public string? DisplayValue { get; set; }
    public BridgeLabelDto? RowData { get; set; }
    public List<BridgeLabelDto?>? ChildList { get; set; }
    public bool? Disabled { get; set; }
    public string? Hint { get; set; }
}

/// <summary>A field's editing state; here only the values it can be set to.</summary>
internal sealed class BridgeComponentDto
{
    public List<BridgeLabelDto?>? PossibleValues { get; set; }
}

internal sealed class BridgePatienceDto
{
    public int? NegotiationPatienceValue { get; set; }
}

/// <summary>The agent's side of the talks: his buttons and the talk so far.</summary>
internal sealed class BridgeTalksSpeakToDto
{
    public List<BridgeTalksActionDto?>? ActionsForButtonsList { get; set; }
    public BridgeTalksNpcDto? PrimaryNpcWithActions { get; set; }
}

internal sealed class BridgeTalksActionDto
{
    public string? ActionTitle { get; set; }
    public bool? IsDisabled { get; set; }
    public bool? IsExitButton { get; set; }
    public bool? Recommended { get; set; }
    public BridgeTalksConfirmationDto? ConfirmationDialogData { get; set; }
}

internal sealed class BridgeTalksConfirmationDto
{
    public string? Description { get; set; }
}

internal sealed class BridgeTalksNpcDto
{
    public List<BridgeTalksSpeechDto?>? SpeechBubbleHistory { get; set; }
}

internal sealed class BridgeTalksSpeechDto
{
    public string? DisplayString { get; set; }
    public bool? IsHuman { get; set; }
}

/// <summary>A value as the game pairs it with its label: a term (Wage, EndDate), a preset, an offered length.</summary>
internal sealed class BridgeValuePairDto
{
    public string? DisplayValue { get; set; }
    public long? PropertyValue { get; set; }
}

/// <summary>A money term's steps: what its + and - can still do, the amount in the user's currency, the presets.</summary>
internal sealed class BridgeCashStepsDto
{
    public bool? CanIncrementValue { get; set; }
    public bool? CanDecrementValue { get; set; }
    public BridgeValuePairDto? ForeignValue { get; set; }
    public List<BridgeValuePairDto?>? IntervalValues { get; set; }
}

/// <summary>An editor's state: greyed out, and what the game says of its value (e.g. "Under minstebeløp").</summary>
internal sealed class BridgeComponentStateDto
{
    public bool? IsDisabled { get; set; }
    public string? InvalidOrDisabledReason { get; set; }

    /// <summary>The padlock is greyed out.</summary>
    public bool? DisableLock { get; set; }

    /// <summary>The padlock's dropdown rows: each a lock's value.</summary>
    public List<BridgeLockRowDto?>? PossibleLockStatuses { get; set; }
}

internal sealed class BridgeLockRowDto
{
    public int? RowData { get; set; }
}

/// <summary>A bonus or clause in the contract with its editor: its amount's steps and presets, its conditions.</summary>
internal sealed class BridgeAddOnEditorDto
{
    [JsonPropertyName(ContractTalksConstants.AddOnName)]
    public string? Name { get; set; }

    [JsonPropertyName(ContractTalksConstants.AddOnCash)]
    public BridgeValuePairDto? Cash { get; set; }

    [JsonPropertyName(ContractTalksConstants.AddOnNumber)]
    public BridgeValuePairDto? Number { get; set; }

    [JsonPropertyName(ContractTalksConstants.AddOnCanBeRemoved)]
    public bool? CanBeRemoved { get; set; }

    [JsonPropertyName(ContractTalksConstants.AddOnPossibleCash)]
    public BridgeCashStepsDto? CashSteps { get; set; }

    [JsonPropertyName(ContractTalksConstants.AddOnPossibleNumbers)]
    public List<BridgeNumberOptionDto?>? Numbers { get; set; }

    [JsonPropertyName(ContractTalksConstants.ComponentState)]
    public BridgeComponentStateDto? State { get; set; }

    [JsonPropertyName(ContractTalksConstants.AddOnLock)]
    public int? Lock { get; set; }
}

/// <summary>A condition a bonus or clause can be set to, as its dropdown lists it (greyed out: the one it has).</summary>
internal sealed class BridgeNumberOptionDto
{
    public BridgeValuePairDto? RowData { get; set; }
    public bool? Disabled { get; set; }
}

/// <summary>The bonuses and clauses the talks list to be added.</summary>
internal sealed class BridgeAddOnOffersDto
{
    [JsonPropertyName(ContractTalksConstants.BonusesCanAdd)]
    public List<BridgeLabelDto?>? BonusesCanAdd { get; set; }

    [JsonPropertyName(ContractTalksConstants.ClausesCanAdd)]
    public List<BridgeLabelDto?>? ClausesCanAdd { get; set; }
}
