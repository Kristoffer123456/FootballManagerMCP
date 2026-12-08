namespace FootballManager.Domain.Status;

/// <summary>Why advancing the game stopped where it did.</summary>
public enum AdvanceStop
{
    /// <summary>A dry run: nothing was pressed.</summary>
    NotApplied,

    /// <summary>The days asked for have passed.</summary>
    DaysPassed,

    /// <summary>A new message matching stopOnMessage arrived.</summary>
    MessageArrived,

    /// <summary>An unread message needs the user's answer before the game goes on.</summary>
    NeedsReply,

    /// <summary>The game wants something of the user: a match day, a screen of the continue flow.</summary>
    NeedsUser,

    /// <summary>The game didn't move on as expected: still processing, or messages that wouldn't open.</summary>
    Stuck,

    /// <summary>One call's most steps or time were used up: call again to go on.</summary>
    StepLimit
}

/// <summary>What advancing the game did: from where to where, what it pressed and read, and why it stopped.</summary>
public class GameAdvance
{
    public bool Applied { get; set; }

    public int Days { get; set; }

    public string? StopOnMessage { get; set; }

    public string? StartDate { get; set; }

    public string? StartState { get; set; }

    public string? EndDate { get; set; }

    public string? EndState { get; set; }

    public AdvanceStop StoppedBecause { get; set; } = AdvanceStop.NotApplied;

    /// <summary>How many times Continue was pressed.</summary>
    public int Presses { get; set; }

    /// <summary>The unread messages opened (and so marked read) so the game would go on, by title.</summary>
    public List<string> MessagesRead { get; set; } = [];

    /// <summary>The messages that arrived while the game advanced.</summary>
    public List<AdvanceMessage> NewMessages { get; set; } = [];

    public List<string> Notes { get; set; } = [];
}

public class AdvanceMessage
{
    public int Id { get; set; }

    public string? Date { get; set; }

    public string? Sender { get; set; }

    public string Title { get; set; } = string.Empty;

    /// <summary>The message waits for the user's answer (get_message_options, reply_to_message).</summary>
    public bool NeedsReply { get; set; }
}
