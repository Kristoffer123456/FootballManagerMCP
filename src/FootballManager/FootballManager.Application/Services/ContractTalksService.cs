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
}

// The game keeps a player's talks on his own record, in two parts: the promises he wants agreed before the contract,
// and the contract. Both answer whether talks are under way or not (then they hold what his agent would open with), so
// the stage is read from what they hold, and a manager's line in the agent's talk is what shows talks under way.
public class ContractTalksService(IContractTalksGameClient game) : IContractTalksService
{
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
