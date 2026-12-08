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

    /// <summary>
    /// Opens the player's talks in the game (the panel his menu's contract entry opens; this starts talks where none
    /// are under way), closing one left open first. False when it didn't show with the agent's buttons.
    /// </summary>
    Task<bool> OpenAsync(int playerId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Presses the agent's button with that label in the open talks, and waits for the panel to answer. False when
    /// the panel isn't open or shows no such button of the agent's: nothing was pressed.
    /// </summary>
    Task<bool> PressAsync(string button, CancellationToken cancellationToken = default);

    /// <summary>Closes the talks panel, whoever opened it; nothing when none is open.</summary>
    Task CloseAsync(CancellationToken cancellationToken = default);
}
