using System.Text.Json.Serialization;
using FootballManager.Infrastructure.Constants;

namespace FootballManager.Infrastructure.Dtos.Transfers;

/// <summary>One club after a player, keyed by the game's property paths.</summary>
internal sealed class BridgeTransferInterestDto
{
    [JsonPropertyName(PlayerTransferConstants.InterestClub)]
    public string? Club { get; set; }

    [JsonPropertyName(PlayerTransferConstants.InterestType)]
    public string? Interest { get; set; }

    [JsonPropertyName(PlayerTransferConstants.InterestOfferType)]
    public string? OfferType { get; set; }

    [JsonPropertyName(PlayerTransferConstants.InterestDate)]
    public string? Date { get; set; }

    [JsonPropertyName(PlayerTransferConstants.InterestCost)]
    public string? Cost { get; set; }
}
