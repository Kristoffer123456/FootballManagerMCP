namespace FootballManager.Api.Requests.Game;

public class AdvanceGameRequest
{
    /// <summary>How many in-game days to advance at most, 1 to 31 (default 1).</summary>
    public int? Days { get; set; }

    /// <summary>Stop as soon as a new message whose title, subtitle or sender contains this arrives, e.g. "Aalberg".</summary>
    public string? StopOnMessage { get; set; }
}
