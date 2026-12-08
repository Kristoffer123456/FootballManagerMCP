namespace FootballManager.Domain.Status;

/// <summary>
/// Where the game's Continue button stands: its state as the game names it (e.g. "CanContinue", "Messages",
/// "Processing", "Tactics", "SubmitTeam") and the game's date.
/// </summary>
public class ContinueStatus
{
    public string? State { get; set; }

    /// <summary>The in-game date, e.g. "2028-08-20".</summary>
    public string? Date { get; set; }

    public bool IsProcessing { get; set; }
}
