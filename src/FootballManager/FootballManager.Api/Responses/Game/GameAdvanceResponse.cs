namespace FootballManager.Api.Responses.Game;

public class GameAdvanceResponse
{
    public bool Applied { get; set; }
    public int Days { get; set; }
    public string? StopOnMessage { get; set; }
    public string? StartDate { get; set; }
    public string? StartState { get; set; }
    public string? EndDate { get; set; }
    public string? EndState { get; set; }
    public string StoppedBecause { get; set; } = string.Empty;
    public int Presses { get; set; }
    public List<string> MessagesRead { get; set; } = [];
    public List<AdvanceMessageResponse> NewMessages { get; set; } = [];
    public List<string> Notes { get; set; } = [];
}

public class AdvanceMessageResponse
{
    public int Id { get; set; }
    public string? Date { get; set; }
    public string? Sender { get; set; }
    public string Title { get; set; } = string.Empty;
    public bool NeedsReply { get; set; }
}
