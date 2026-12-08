using System.Text.RegularExpressions;
using FluentResults;
using FootballManager.Application.Exceptions;
using FootballManager.Application.Interfaces;
using FootballManager.Application.ResultErrors;
using FootballManager.Domain.Transfers;

namespace FootballManager.Application.Services;

public interface ITransferActivityService
{
    Task<Result<TransferActivity>> GetTransferActivityAsync(CancellationToken cancellationToken = default);
}

public class TransferActivityService(ITransferActivityGameClient gameClient) : ITransferActivityService
{
    public async Task<Result<TransferActivity>> GetTransferActivityAsync(CancellationToken cancellationToken = default)
    {
        TransferActivityReadout readout;

        try
        {
            readout = await gameClient.GetTransferActivityAsync(cancellationToken);
        }
        catch (GameUnavailableException exception)
        {
            return Result.Fail<TransferActivity>(new GameUnavailableError(exception.Message));
        }

        return Result.Ok(new TransferActivity
        {
            Counts = readout.Counts,
            IncomingValue = readout.IncomingValue,
            OutgoingValue = readout.OutgoingValue,
            Negotiations = readout.Players
                .SelectMany(player => Negotiations(player, readout.UserClub))
                .DistinctBy(negotiation => (negotiation.PlayerId, negotiation.Direction, negotiation.Club, negotiation.Type, negotiation.Fee, negotiation.Status))
                .OrderByDescending(negotiation => negotiation.RequiresResponse)
                .ToList()
        });
    }

    // One per offer; a player the game lists without offers keeps his row, with what the row itself says.
    // An offer the screen lists under both directions (FM27 27.1.1 did so with the user's own bid) comes out once: its
    // direction is told by the user's club buying or selling, and identical rows are merged.
    private static IEnumerable<TransferNegotiation> Negotiations(TransferActivityPlayer player, string? userClub)
    {
        if (player.Offers.Count == 0)
        {
            return [Negotiation(player, new TransferActivityOffer { Status = player.Status }, userClub)];
        }

        return player.Offers.Select(offer => Negotiation(player, offer, userClub));
    }

    private static TransferNegotiation Negotiation(TransferActivityPlayer player, TransferActivityOffer offer, string? userClub)
    {
        var direction = DirectionOf(offer, userClub) ?? player.Direction;

        return new TransferNegotiation
        {
            PlayerId = player.PlayerId,
            PlayerName = player.Name,
            Direction = direction,
            Club = direction == TransferDirection.In ? offer.SellingClub : offer.BuyingClub,
            Type = offer.Type,
            Fee = PlainText(offer.Fee),
            Wage = player.Wage,
            Status = offer.Status ?? player.Status,
            RequiresResponse = offer.RequiresResponse
        };
    }

    private static TransferDirection? DirectionOf(TransferActivityOffer offer, string? userClub)
    {
        if (string.IsNullOrEmpty(userClub))
        {
            return null;
        }

        if (string.Equals(offer.BuyingClub, userClub, StringComparison.Ordinal))
        {
            return TransferDirection.In;
        }

        return string.Equals(offer.SellingClub, userClub, StringComparison.Ordinal) ? TransferDirection.Out : null;
    }

    // The game marks the fee up for its table ("<b>Kr 4mill</b>"): the text without the tags.
    private static string? PlainText(string? text)
    {
        return text is null ? null : Regex.Replace(text, "<[^>]+>", string.Empty).Trim();
    }
}
