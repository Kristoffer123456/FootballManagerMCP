using FootballManager.Application.Interfaces;
using FootballManager.Domain.Transfers;
using FootballManager.Infrastructure.Constants;
using FootballManager.Infrastructure.Dtos.Transfers;
using Mapster;

namespace FootballManager.Infrastructure.Clients;

// A player's transfer state through the plugin, read on his own record where the scouting lookup reaches him. Read only.
internal sealed class PlayerTransferStatusBridgeClient(GameBridge bridge, IPlayerPlaces places) : IPlayerTransferStatusGameClient
{
    public async Task<PlayerTransferStatus?> ReadAsync(int playerId, CancellationToken cancellationToken = default)
    {
        if (await places.PlaceOfAsync(playerId, cancellationToken) is not { } place)
        {
            return null;
        }

        var player = (await bridge.GetRecordAsync<BridgePlayerTransferStatusDto>(
            place.Read().WithHumanAndTeam().Props(PlayerTransferConstants.Properties), cancellationToken)).Values;

        if (player.Id != playerId)
        {
            return null;
        }

        var interest = await bridge.GetListAsync<BridgeTransferInterestDto>(
            place.ReadList(PlayerTransferConstants.Interest).WithHumanAndTeam().Props(PlayerTransferConstants.InterestProperties),
            cancellationToken);

        var status = player.Adapt<PlayerTransferStatus>();
        status.PlayerId = playerId;
        status.Name = player.Name ?? "";
        status.Interest = interest.Items.Select(item => item.Values).ToList().Adapt<List<TransferInterest>>();
        return status;
    }
}
