using FluentResults;
using FootballManager.Application.Exceptions;
using FootballManager.Application.Interfaces;
using FootballManager.Application.ResultErrors;
using FootballManager.Domain.Scouting;
using FootballManager.Domain.Transfers;

namespace FootballManager.Application.Services;

public interface IPlayerTransferStatusService
{
    /// <summary>
    /// Where a player stands in the transfer market, read live: his club's status for him, the clubs after him, what
    /// the user's club may do now (his menu), and its offers for him under way. Read only.
    /// </summary>
    Task<Result<PlayerTransferStatus>> GetAsync(int playerId, CancellationToken cancellationToken = default);
}

// The game keeps no record of a bid once its talks end: the transfer activity drops it, and the inbox keeps only its
// newest messages. What it does keep is the player's own state, read here, so a deal that stalled can still be seen.
public class PlayerTransferStatusService(
    IPlayerTransferStatusGameClient game, ITransferActivityService activity, IScoutingEditorGameClient menus)
    : IPlayerTransferStatusService
{
    // The menu entries that tell where a pursuit stands.
    private static readonly PlayerMenuAction[] Recruitment =
    [
        PlayerMenuAction.MakeOffer, PlayerMenuAction.WithdrawOffer, PlayerMenuAction.NegotiateContract, PlayerMenuAction.OfferTrial,
        PlayerMenuAction.EndTrial
    ];

    public async Task<Result<PlayerTransferStatus>> GetAsync(int playerId, CancellationToken cancellationToken = default)
    {
        try
        {
            if (await game.ReadAsync(playerId, cancellationToken) is not { } status)
            {
                return Result.Fail<PlayerTransferStatus>(new EntityDoesNotExistError());
            }

            var negotiations = await activity.GetTransferActivityAsync(cancellationToken);

            if (negotiations.IsFailed)
            {
                return Result.Fail<PlayerTransferStatus>(negotiations.Errors);
            }

            status.Negotiations = negotiations.Value.Negotiations.Where(negotiation => negotiation.PlayerId == playerId).ToList();

            var offered = await menus.GetOfferedActionsAsync(playerId, cancellationToken);
            status.MenuActions = Recruitment.Where(offered.Contains).Select(action => action.ToString()).ToList();

            status.Notes.AddRange(Notes(status));
            return Result.Ok(status);
        }
        catch (GameUnavailableException exception)
        {
            return Result.Fail<PlayerTransferStatus>(new GameUnavailableError(exception.Message));
        }
    }

    private static IEnumerable<string> Notes(PlayerTransferStatus status)
    {
        if (status.Negotiations.Count == 0)
        {
            yield return "The user's club has no offer for him under way: its transfer activity lists none. A bid whose " +
                         "talks ended (refused, withdrawn, or the player's contract not agreed) leaves no row there.";
        }

        if (status.RequiresPromises == true)
        {
            yield return "His contract talks begin with promises he wants agreed first (the game's pre-contract promises).";
        }
    }
}
