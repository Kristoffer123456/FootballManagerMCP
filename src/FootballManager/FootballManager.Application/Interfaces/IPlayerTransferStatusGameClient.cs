using FootballManager.Domain.Transfers;

namespace FootballManager.Application.Interfaces;

public interface IPlayerTransferStatusGameClient
{
    /// <summary>
    /// The player's transfer status as the game holds him, without the club's negotiations and his menu (the service
    /// adds those); null when no list the tools read (the scouting lists, a squad, the game's search box) holds him.
    /// </summary>
    Task<PlayerTransferStatus?> ReadAsync(int playerId, CancellationToken cancellationToken = default);
}
