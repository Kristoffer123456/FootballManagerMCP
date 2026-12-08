using Asp.Versioning;
using FootballManager.Api.Extensions;
using FootballManager.Api.Requests.Game;
using FootballManager.Api.Responses.Game;
using FootballManager.Application.Services;
using FootballManager.Domain.Status;
using Mapster;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace FootballManager.Api.Controllers;

[ApiController]
[ApiVersion(Versions.V1)]
[Route("api/v{version:apiVersion}/game")]
public class GameController(IGameAdvanceService advanceService) : ControllerBase
{
    /// <summary>
    /// Moves the game on with its Continue button for up to the days asked, stopping early at a matching message, a
    /// message needing an answer, or anything the game wants of the user (a match day). Only with apply=true.
    /// </summary>
    [HttpPost("advance")]
    public async Task<Results<Ok<GameAdvanceResponse>, BadRequest, NotFound, ProblemHttpResult>> AdvanceAsync(
        [FromBody] AdvanceGameRequest request,
        [FromQuery] bool apply = false,
        CancellationToken cancellationToken = default)
    {
        var result = await advanceService.AdvanceAsync(request.Days ?? 1, request.StopOnMessage, apply, cancellationToken);
        return result.ToGetResult<GameAdvance, GameAdvanceResponse>(advance => advance.Adapt<GameAdvanceResponse>());
    }
}
