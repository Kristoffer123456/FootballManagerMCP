using System.Globalization;
using FluentResults;
using FootballManager.Application.Exceptions;
using FootballManager.Application.Interfaces;
using FootballManager.Application.ResultErrors;
using FootballManager.Domain.Messages;
using FootballManager.Domain.Status;

namespace FootballManager.Application.Services;

public interface IGameAdvanceService
{
    /// <summary>
    /// Moves the game on by pressing its Continue button, as the user would, for up to <paramref name="days"/> days:
    /// unread messages that need no answer are opened so it goes on; it stops early when a message matching
    /// <paramref name="stopOnMessage"/> arrives, when a message needs the user's answer, and at anything else the game
    /// wants of the user (a match day). Presses only when <paramref name="apply"/> is set, through the save guard.
    /// </summary>
    Task<Result<GameAdvance>> AdvanceAsync(int days, string? stopOnMessage, bool apply, CancellationToken cancellationToken = default);
}

public class GameAdvanceService(IContinueGameClient game, IInboxGameClient inbox, ISaveGuard saveGuard, TimeProvider time)
    : IGameAdvanceService
{
    public const int MaxDays = 31;

    /// <summary>The most times one call presses Continue or opens the messages: a day can take several steps.</summary>
    public const int MaxSteps = 150;

    // The Continue button's states the tool acts on; any other is the user's to handle.
    public const string CanContinue = "CanContinue";
    public const string Messages = "Messages";
    public const string Processing = "Processing";

    /// <summary>
    /// Screens of the continue flow that only show what happened, which Continue moves past as the user's click does:
    /// the other results after a match ("AroundTheWorld"), the day's results as they come in ("Results"), the news front
    /// page ("NewsForYou"), the day's matches elsewhere ("Fixtures"), a competition's table ("CompetitionOverview"), the
    /// managers' jobs open elsewhere ("ManagerVacancies"). A match of the user's own still stops at its team selection.
    /// </summary>
    public static readonly HashSet<string> PassThrough = ["AroundTheWorld", "Results", "NewsForYou", "Fixtures", "CompetitionOverview", "ManagerVacancies"];

    /// <summary>How long one call goes on: the MCP server waits 3 minutes for an answer.</summary>
    public static readonly TimeSpan TimeBudget = TimeSpan.FromSeconds(140);

    // How many of the newest messages are compared to tell the new ones.
    private const int InboxWindow = 50;

    public async Task<Result<GameAdvance>> AdvanceAsync(
        int days, string? stopOnMessage, bool apply, CancellationToken cancellationToken = default)
    {
        if (days is < 1 or > MaxDays)
        {
            return Refuse("days", $"days is how many in-game days to advance, 1 to {MaxDays}.");
        }

        try
        {
            var start = await game.ReadAsync(cancellationToken);

            if (!TryDate(start.Date, out var startDate))
            {
                return Refuse("game", "The game's date couldn't be read: is a save open? Nothing was pressed.");
            }

            var advance = new GameAdvance
            {
                Applied = apply,
                Days = days,
                StopOnMessage = string.IsNullOrWhiteSpace(stopOnMessage) ? null : stopOnMessage.Trim(),
                StartDate = start.Date,
                StartState = start.State,
                EndDate = start.Date,
                EndState = start.State
            };

            if (!apply)
            {
                advance.Notes.Add(DryRunNote(start, startDate.AddDays(days), advance.StopOnMessage));
                return Result.Ok(advance);
            }

            var clearance = await saveGuard.PrepareWriteAsync(cancellationToken);

            if (clearance.IsFailed)
            {
                return Result.Fail<GameAdvance>(clearance.Errors);
            }

            advance.Notes.Add(clearance.Value.IsTestSave
                ? $"Advanced the test save '{clearance.Value.SaveName}'."
                : $"Advanced '{clearance.Value.SaveName}', copied first to {clearance.Value.Backup}.");

            await RunAsync(advance, startDate.AddDays(days), cancellationToken);
            return Result.Ok(advance);
        }
        catch (GameUnavailableException exception)
        {
            return Result.Fail<GameAdvance>(new GameUnavailableError(exception.Message));
        }
        catch (GameRejectedException exception)
        {
            return Refuse("game", exception.Message);
        }
    }

    private async Task RunAsync(GameAdvance advance, DateOnly until, CancellationToken cancellationToken)
    {
        var known = (await inbox.GetInboxAsync(false, 0, InboxWindow, false, cancellationToken)).Messages
            .Select(message => message.Id)
            .ToHashSet();
        var status = await game.ReadAsync(cancellationToken);
        var began = time.GetTimestamp();

        for (var step = 0; step < MaxSteps; step++)
        {
            Record(advance, status);

            if (time.GetElapsedTime(began) > TimeBudget)
            {
                Stop(advance, AdvanceStop.StepLimit,
                    $"Stopped after {TimeBudget.TotalSeconds:0} seconds at {status.Date}, so the call can answer: call " +
                    "again (with the days left) to go on.");
                return;
            }

            if (await NewMessagesAsync(advance, known, cancellationToken) is { } stop)
            {
                Stop(advance, stop.Reason, stop.Note);
                return;
            }

            if (status.State == CanContinue && TryDate(status.Date, out var date) && date >= until)
            {
                Stop(advance, AdvanceStop.DaysPassed, $"{advance.Days} day(s) passed: the game is at {status.Date}.");
                return;
            }

            switch (status.State)
            {
                case CanContinue:
                case { } state when PassThrough.Contains(state):
                    status = await game.PressAsync(cancellationToken);
                    advance.Presses++;
                    break;

                case Processing:
                    status = await game.ReadAsync(cancellationToken);

                    if (status.State == Processing)
                    {
                        Record(advance, status);
                        Stop(advance, AdvanceStop.Stuck, "The game is still processing. Check get_status, then call again.");
                        return;
                    }

                    break;

                case Messages:
                    if (await AwaitingReplyAsync(cancellationToken) is { Count: > 0 } awaiting)
                    {
                        Stop(advance, AdvanceStop.NeedsReply,
                            $"Unread message(s) wait for the user's answer before the game goes on: {Titles(awaiting)}. " +
                            "get_message_options shows the answers; reply_to_message sends one the user picks.");
                        return;
                    }

                    var opened = await game.OpenUnreadMessagesAsync(cancellationToken);

                    // Continue shows the message list when another screen is up; then they can be opened.
                    if (opened.Count == 0)
                    {
                        await game.PressAsync(cancellationToken);
                        advance.Presses++;
                        opened = await game.OpenUnreadMessagesAsync(cancellationToken);
                    }

                    if (opened.Count == 0)
                    {
                        Stop(advance, AdvanceStop.Stuck,
                            "The game waits on its messages, but none could be opened from the message list. Ask the " +
                            "user to read them in the game.");
                        return;
                    }

                    advance.MessagesRead.AddRange(opened);
                    status = await game.ReadAsync(cancellationToken);
                    break;

                default:
                    Stop(advance, AdvanceStop.NeedsUser,
                        $"The game wants the user now (Continue's state: {status.State ?? "unknown"}), e.g. a match day's " +
                        "team selection or a screen of the continue flow. Ask the user to take it from here in the game.");
                    return;
            }
        }

        Record(advance, status);
        Stop(advance, AdvanceStop.StepLimit, $"Stopped after {MaxSteps} steps: call again to go on.");
    }

    // The messages since the call began, kept on the result; a stop when one matches stopOnMessage or needs an answer.
    private async Task<(AdvanceStop Reason, string Note)?> NewMessagesAsync(
        GameAdvance advance, HashSet<int> known, CancellationToken cancellationToken)
    {
        var arrived = (await inbox.GetInboxAsync(false, 0, InboxWindow, false, cancellationToken)).Messages
            .Where(message => known.Add(message.Id))
            .ToList();

        foreach (var message in arrived)
        {
            var options = await inbox.GetMessageOptionsAsync(message.Id, cancellationToken);
            advance.NewMessages.Add(new AdvanceMessage
            {
                Id = message.Id, Date = message.Date, Sender = message.Sender, Title = message.Title,
                NeedsReply = options is not null && NeedsReply(options)
            });
        }

        if (advance.StopOnMessage is { } wanted
            && arrived.FirstOrDefault(message => Matches(message, wanted)) is { } match)
        {
            return (AdvanceStop.MessageArrived, $"'{match.Title}' ({match.Sender}) arrived on {match.Date}.");
        }

        return null;
    }

    private async Task<List<MessageOptions>> AwaitingReplyAsync(CancellationToken cancellationToken)
    {
        var unread = (await inbox.GetInboxAsync(true, 0, InboxWindow, false, cancellationToken)).Messages;
        var awaiting = new List<MessageOptions>();

        foreach (var message in unread)
        {
            if (await inbox.GetMessageOptionsAsync(message.Id, cancellationToken) is { } options && NeedsReply(options))
            {
                awaiting.Add(options);
            }
        }

        return awaiting;
    }

    private static bool NeedsReply(MessageOptions options)
    {
        return options.HasRequiredAction && !options.HasReplied;
    }

    private static bool Matches(InboxMessage message, string wanted)
    {
        return message.Title.Contains(wanted, StringComparison.CurrentCultureIgnoreCase)
               || (message.Sender?.Contains(wanted, StringComparison.CurrentCultureIgnoreCase) ?? false)
               || (message.Subtitle?.Contains(wanted, StringComparison.CurrentCultureIgnoreCase) ?? false);
    }

    private static string Titles(List<MessageOptions> messages)
    {
        return string.Join("; ", messages.Select(message => $"'{message.Title}' (id {message.MessageId})"));
    }

    private static void Record(GameAdvance advance, ContinueStatus status)
    {
        advance.EndDate = status.Date ?? advance.EndDate;
        advance.EndState = status.State;
    }

    private static void Stop(GameAdvance advance, AdvanceStop reason, string note)
    {
        advance.StoppedBecause = reason;
        advance.Notes.Add(note);
    }

    private static string DryRunNote(ContinueStatus start, DateOnly until, string? stopOnMessage)
    {
        var now = start.State switch
        {
            CanContinue => "Continue can be pressed now.",
            { } state when PassThrough.Contains(state) => $"The game shows {state}, which Continue moves past.",
            Messages => "The game waits on unread messages: those needing no answer are opened first.",
            Processing => "The game is processing now.",
            _ => $"Continue's state is {start.State ?? "unknown"}: the game wants the user first (e.g. a match day), so " +
                 "applying would stop at once."
        };

        return $"Nothing was pressed. {now} Applying presses Continue until {until:yyyy-MM-dd}" +
               (stopOnMessage is null ? "" : $" or a message matching '{stopOnMessage}' arrives") +
               ", and stops earlier at a message needing an answer or anything the game wants of the user, such as a " +
               "match day.";
    }

    private static bool TryDate(string? text, out DateOnly date)
    {
        return DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
    }

    private static Result<GameAdvance> Refuse(string field, string reason)
    {
        return Result.Fail<GameAdvance>(new ValidationError(field, [reason]));
    }
}
