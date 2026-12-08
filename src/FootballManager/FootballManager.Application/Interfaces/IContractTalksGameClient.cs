using FootballManager.Domain.Contracts;

namespace FootballManager.Application.Interfaces;

public interface IContractTalksGameClient
{
    /// <summary>
    /// The player's contract talks with the user's club as the game holds them, read on him without opening them, and
    /// without the stage and notes (the service adds those); null when no list the tools read (the scouting lists, a
    /// squad, the game's search box) holds him.
    /// </summary>
    Task<ContractTalks?> ReadAsync(int playerId, CancellationToken cancellationToken = default);
}
