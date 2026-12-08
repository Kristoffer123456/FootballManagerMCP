using Asp.Versioning;
using FootballManager.Api.Extensions;
using FootballManager.Api.Requests.Transfers;
using FootballManager.Api.Responses.Transfers;
using FootballManager.Application.Services;
using FootballManager.Domain.Transfers;
using Mapster;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace FootballManager.Api.Controllers;

[ApiController]
[ApiVersion(Versions.V1)]
[Route("api/v{version:apiVersion}/transfers")]
public class TransfersController(
    ITransferService transferService, IPlayerExitService exitService, IPlayerTransferStatusService statusService) : ControllerBase
{
    /// <summary>
    /// Where a player stands in the transfer market, read live: his club's status for him, the clubs after him, what
    /// the user's club may do now, and its offers for him under way. Read only.
    /// </summary>
    [HttpGet("{playerId:int}/status")]
    public async Task<Results<Ok<PlayerTransferStatusResponse>, BadRequest, NotFound, ProblemHttpResult>> GetStatusAsync(
        int playerId,
        CancellationToken cancellationToken = default)
    {
        var result = await statusService.GetAsync(playerId, cancellationToken);
        return result.ToGetResult<PlayerTransferStatus, PlayerTransferStatusResponse>(status => status.Adapt<PlayerTransferStatusResponse>());
    }

    /// <summary>
    /// Makes a transfer offer for a player through the game's offer panel, its fee moved to exactly the one asked; only
    /// with apply=true. A dry run shows the player, his club and the fee.
    /// </summary>
    [HttpPost("offer")]
    public async Task<Results<Ok<TransferOfferResponse>, BadRequest, NotFound, ProblemHttpResult>> MakeOfferAsync(
        [FromBody] MakeTransferOfferRequest request,
        [FromQuery] bool apply = false,
        CancellationToken cancellationToken = default)
    {
        var result = await transferService.MakeOfferAsync(
            request.PlayerId, request.Terms ?? OfferTerms.Fee, request.Fee, request.ExpectedTotal, apply, cancellationToken);
        return result.ToGetResult<TransferOffer, TransferOfferResponse>(offer => offer.Adapt<TransferOfferResponse>());
    }

    /// <summary>
    /// Changes how one of the club's own players may leave through his menu in the game: his transfer status, taking
    /// him off the transfer or loan list, offering him to clubs, recalling or extending a loan. Only with apply=true; a
    /// dry run lists the menu's entries and where he stands.
    /// </summary>
    [HttpPost("exit")]
    public async Task<Results<Ok<PlayerExitResponse>, BadRequest, NotFound, ProblemHttpResult>> ChangeExitAsync(
        [FromBody] PlayerExitRequest request,
        [FromQuery] bool apply = false,
        CancellationToken cancellationToken = default)
    {
        var result = await exitService.ChangeAsync(request.PlayerId, request.Action, request.Choice, apply, cancellationToken);
        return result.ToGetResult<PlayerExit, PlayerExitResponse>(exit => exit.Adapt<PlayerExitResponse>());
    }
}
