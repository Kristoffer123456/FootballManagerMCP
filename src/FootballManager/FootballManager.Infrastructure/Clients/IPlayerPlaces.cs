namespace FootballManager.Infrastructure.Clients;

/// <summary>
/// Where the tools can reach a player by his FM id, for clients that read him beyond what the scouting client does:
/// the scouting editor's lookup (the scouting lists, the player search's results, a squad, the game's search box).
/// </summary>
internal interface IPlayerPlaces
{
    /// <summary>The place he's read at now, or null when no list the tools read holds him.</summary>
    Task<PlayerPlace?> PlaceOfAsync(int playerId, CancellationToken cancellationToken = default);
}
