using System.Text.Json.Serialization;
using FootballManager.Infrastructure.Constants;

namespace FootballManager.Infrastructure.Dtos.Transfers;

/// <summary>A player's transfer state, keyed by the game's property paths.</summary>
internal sealed class BridgePlayerTransferStatusDto
{
    [JsonPropertyName(GameConstants.UniqueId)]
    public int? Id { get; set; }

    [JsonPropertyName(GameConstants.Name)]
    public string? Name { get; set; }

    [JsonPropertyName(PlayerTransferConstants.Club)]
    public string? Club { get; set; }

    [JsonPropertyName(PlayerTransferConstants.ClubTransferStatus)]
    public string? ClubTransferStatus { get; set; }

    [JsonPropertyName(PlayerTransferConstants.Wage)]
    public string? Wage { get; set; }

    [JsonPropertyName(PlayerTransferConstants.ValueRange)]
    public string? ValueRange { get; set; }

    [JsonPropertyName(PlayerTransferConstants.ActiveOffers)]
    public int? ActiveOffers { get; set; }

    [JsonPropertyName(PlayerTransferConstants.RecentOfferType)]
    public string? RecentOfferType { get; set; }

    [JsonPropertyName(PlayerTransferConstants.CanMakeOffer)]
    public bool? CanMakeOffer { get; set; }

    [JsonPropertyName(PlayerTransferConstants.CanBeOfferedContract)]
    public bool? CanBeOfferedContract { get; set; }

    [JsonPropertyName(PlayerTransferConstants.RequiresPromises)]
    public bool? RequiresPromises { get; set; }
}
