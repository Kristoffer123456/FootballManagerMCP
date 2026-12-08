using FluentResults;
using FootballManager.Application.Exceptions;
using FootballManager.Application.Interfaces;
using FootballManager.Application.ResultErrors;
using FootballManager.Domain.Contracts;

namespace FootballManager.Application.Services;

public interface IContractTalksService
{
    /// <summary>
    /// A player's contract talks with the user's club, read live without opening them: where they stand, the promises
    /// he wants, the contract terms, what his agent says and the buttons the agent gives. Read only.
    /// </summary>
    Task<Result<ContractTalks>> GetAsync(int playerId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Presses one of the agent's buttons in the stage the talks are at, by its label: the talks are opened in the
    /// game (which starts them where none are under way), the button pressed and the panel closed again. A button of
    /// the contract stage sends the contract on the table, so it's pressed only when expectedWage and expectedLength
    /// match those terms. Buttons that end the talks are refused (the game asks to confirm in a dialog). A dry run
    /// unless <paramref name="apply"/>; writes go through the save guard.
    /// </summary>
    Task<Result<ContractTalksPress>> PressAsync(
        int playerId, string button, bool apply, string? expectedWage = null, string? expectedLength = null,
        CancellationToken cancellationToken = default);
}

// The game keeps a player's talks on his own record, in two parts: the promises he wants agreed before the contract,
// and the contract. Both answer whether talks are under way or not (then they hold what his agent would open with), so
// the stage is read from what they hold, and a manager's line in the agent's talk is what shows talks under way.
public class ContractTalksService(IContractTalksGameClient game, ISaveGuard saveGuard) : IContractTalksService
{
    public async Task<Result<ContractTalksPress>> PressAsync(
        int playerId, string button, bool apply, string? expectedWage = null, string? expectedLength = null,
        CancellationToken cancellationToken = default)
    {
        var read = await GetAsync(playerId, cancellationToken);

        if (read.IsFailed)
        {
            return Result.Fail<ContractTalksPress>(read.Errors);
        }

        var talks = read.Value;
        var agent = AgentAt(talks);
        var shown = agent?.Actions ?? [];
        var action = shown.FirstOrDefault(candidate => Same(candidate.Title, button));

        if (action is null)
        {
            return Refuse($"{talks.Name}'s agent shows no button '{button}' at the {talks.Stage} stage now; he shows: " +
                          $"{(shown.Count == 0 ? "none" : string.Join(", ", shown.Select(Described)))}. Nothing was pressed.");
        }

        if (!action.Enabled)
        {
            return Refuse($"'{action.Title}' is greyed out in the game now: pressing it does nothing. Nothing was pressed.");
        }

        if (action.EndsTalks)
        {
            return Refuse($"'{action.Title}' ends the talks, and the game asks to confirm that in a dialog this tool doesn't " +
                          "answer yet: ask the user to end them in the game. Nothing was pressed.");
        }

        if (talks.Stage == ContractTalksStage.Contract
            && (!Same(talks.Terms?.Wage, expectedWage) || !Same(talks.Terms?.Length, expectedLength)))
        {
            return Refuse($"'{action.Title}' sends the contract on the table to his agent: give expectedWage and " +
                          "expectedLength as get_contract_talks shows the terms the user agreed to. They are now: wage " +
                          $"'{talks.Terms?.Wage}', length '{talks.Terms?.Length}'. Nothing was pressed.");
        }

        var press = new ContractTalksPress
        {
            PlayerId = playerId, Name = talks.Name, Button = action.Title, Stage = talks.Stage, Talks = talks
        };

        if (!apply)
        {
            press.Notes.Add($"Dry run: nothing was pressed. With apply=true the tool opens his talks in the game, presses " +
                            $"'{action.Title}' and closes them again; the talks stay where the press leaves them.");

            if (!UnderWay(talks))
            {
                press.Notes.Add("No talks are under way: opening them starts them, as his menu's contract entry does.");
            }

            return Result.Ok(press);
        }

        try
        {
            var clearance = await saveGuard.PrepareWriteAsync(cancellationToken);

            if (clearance.IsFailed)
            {
                return Result.Fail<ContractTalksPress>(clearance.Errors);
            }

            press.Notes.Add(clearance.Value.Backup is null
                ? $"Written to the test save '{clearance.Value.SaveName}', without a copy."
                : $"Copied '{clearance.Value.SaveName}' to {clearance.Value.Backup} before writing.");

            try
            {
                if (!await game.OpenAsync(playerId, cancellationToken))
                {
                    return Result.Fail<ContractTalksPress>(new GameUnavailableError(
                        "His talks didn't show in the game with the agent's buttons: nothing was pressed."));
                }

                if (!await game.PressAsync(action.Title, cancellationToken))
                {
                    return Refuse($"The open talks showed no button '{action.Title}' of the agent's (the panel may show " +
                                  "another stage than his record): nothing was pressed.");
                }

                press.Applied = true;
            }
            finally
            {
                await game.CloseAsync(CancellationToken.None);
            }

            var after = await GetAsync(playerId, cancellationToken);

            if (after.IsFailed)
            {
                press.Notes.Add("Pressed, but the talks couldn't be read back: read them with get_contract_talks.");
                return Result.Ok(press);
            }

            press.AgentReply = NewLines(talks.PromisesAgent, after.Value.PromisesAgent)
                .Concat(NewLines(talks.ContractAgent, after.Value.ContractAgent))
                .ToList();
            press.Talks = after.Value;
            press.Notes.Add("The talks panel was closed again; the talks stay where the press left them.");
            return Result.Ok(press);
        }
        catch (GameUnavailableException exception)
        {
            return Result.Fail<ContractTalksPress>(new GameUnavailableError(exception.Message));
        }
        catch (GameRejectedException exception)
        {
            return Refuse($"The game refused: {exception.Message}");
        }
    }

    private static ContractTalksAgent? AgentAt(ContractTalks talks)
    {
        return talks.Stage == ContractTalksStage.Contract ? talks.ContractAgent : talks.PromisesAgent;
    }

    private static string Described(ContractTalksAction action)
    {
        return action.Enabled ? $"'{action.Title}'" : $"'{action.Title}' (greyed out)";
    }

    // The agent's lines after the press that weren't there before (the talk only grows while it lasts).
    private static IEnumerable<string> NewLines(ContractTalksAgent? before, ContractTalksAgent? after)
    {
        var known = before?.Lines.Count ?? 0;
        return (after?.Lines ?? []).Skip(after?.Lines.Count >= known ? known : 0)
            .Where(line => !line.FromManager)
            .Select(line => line.Text);
    }

    // As the game writes them, its spaces in money ("Kr 1 350 000") being no-break ones.
    private static bool Same(string? shown, string? given)
    {
        return shown is not null && given is not null
               && string.Equals(Spaced(shown), Spaced(given), StringComparison.CurrentCultureIgnoreCase);
    }

    private static string Spaced(string text)
    {
        return string.Join(' ', text.Replace(' ', ' ').Replace(' ', ' ').Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    private static Result<ContractTalksPress> Refuse(string reason)
    {
        return Result.Fail<ContractTalksPress>(new ValidationError("button", [reason]));
    }

    public async Task<Result<ContractTalks>> GetAsync(int playerId, CancellationToken cancellationToken = default)
    {
        try
        {
            if (await game.ReadAsync(playerId, cancellationToken) is not { } talks)
            {
                return Result.Fail<ContractTalks>(new EntityDoesNotExistError());
            }

            talks.Stage = StageOf(talks);
            talks.Notes.AddRange(Notes(talks));
            return Result.Ok(talks);
        }
        catch (GameUnavailableException exception)
        {
            return Result.Fail<ContractTalks>(new GameUnavailableError(exception.Message));
        }
    }

    private static ContractTalksStage StageOf(ContractTalks talks)
    {
        if (talks.Willing == false)
        {
            return ContractTalksStage.Unwilling;
        }

        return talks.PromisesAgreed == true || talks.RequiresPromises == false ? ContractTalksStage.Contract : ContractTalksStage.Promises;
    }

    private static IEnumerable<string> Notes(ContractTalks talks)
    {
        if (talks.Stage == ContractTalksStage.Unwilling)
        {
            yield return "He won't talk to the club now" +
                         (string.IsNullOrWhiteSpace(talks.Willingness) ? "." : $": {OneLine(talks.Willingness)}");
        }

        if (!UnderWay(talks))
        {
            yield return "Nothing shows talks under way (no line of the manager's in the agent's talk, no promises agreed): " +
                         "the game shows what his agent would open with.";
        }

        if (talks.Stage == ContractTalksStage.Promises)
        {
            yield return "The promises come first: the contract terms are what his agent would ask once they are agreed.";
        }

        yield return "Read only: the talks were not opened, and nothing was changed.";
    }

    // The game writes its reasons as paragraphs.
    private static string OneLine(string text)
    {
        return string.Join(' ', text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }

    private static bool UnderWay(ContractTalks talks)
    {
        return talks.PromisesAgreed == true
               || new[] { talks.PromisesAgent, talks.ContractAgent }.Any(agent => agent?.Lines.Any(line => line.FromManager) == true);
    }
}
