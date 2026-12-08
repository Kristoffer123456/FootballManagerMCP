using System.Text.Json.Serialization;
using FootballManager.Infrastructure.Constants;
using FootballManager.Infrastructure.Dtos.Scouting;

namespace FootballManager.Infrastructure.Dtos.Contracts;

/// <summary>A first-team player's contract, keyed by the game's property paths.</summary>
internal sealed class BridgeContractRowDto
{
    [JsonPropertyName(GameConstants.UniqueId)]
    public int? Id { get; set; }

    [JsonPropertyName(GameConstants.Name)]
    public string? Name { get; set; }

    [JsonPropertyName(ContractListConstants.Wage)]
    public BridgeSortedValueDto? Wage { get; set; }

    [JsonPropertyName(ContractListConstants.EndDate)]
    public string? EndDate { get; set; }

    [JsonPropertyName(ContractListConstants.HasEndDate)]
    public bool? HasEndDate { get; set; }

    [JsonPropertyName(ContractListConstants.TimeRemaining)]
    public string? TimeRemaining { get; set; }

    [JsonPropertyName(ContractListConstants.Type)]
    public BridgeSortedValueDto? Type { get; set; }

    [JsonPropertyName(ContractListConstants.AgreedPlayingTime)]
    public BridgeSortedValueDto? AgreedPlayingTime { get; set; }

    [JsonPropertyName(ContractListConstants.ReleaseClause)]
    public BridgeSortedValueDto? ReleaseClause { get; set; }

    [JsonPropertyName(ContractListConstants.ClausesCount)]
    public int? ClausesCount { get; set; }

    [JsonPropertyName(ContractListConstants.HasRenewalOffer)]
    public bool? HasRenewalOffer { get; set; }

    [JsonPropertyName(ContractListConstants.StaffAdvice)]
    public string? StaffAdvice { get; set; }
}
