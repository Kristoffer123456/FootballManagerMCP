using System.Globalization;
using FluentResults;
using FootballManager.Application.Exceptions;
using FootballManager.Application.Interfaces;
using FootballManager.Application.ResultErrors;
using FootballManager.Domain.Saves;
using FootballManager.Domain.Transfers;

namespace FootballManager.Application.Services;

public interface ITransferService
{
    /// <summary>
    /// Bids for the player through the game's transfer offer panel, opened from his menu. With
    /// <see cref="OfferTerms.Fee"/> the panel's fee is moved with its +/− buttons to exactly <paramref name="fee"/>;
    /// otherwise a button of the panel fills the terms in (the director of football's suggestion, or the selling club's
    /// demands), which a dry run opens the panel to read and closes it again. Sent only when <paramref name="apply"/> is
    /// set, through the save guard, and only when the panel shows exactly the fee, or the total cost
    /// (<paramref name="expectedTotal"/>), agreed to.
    /// </summary>
    Task<Result<TransferOffer>> MakeOfferAsync(
        int playerId, OfferTerms terms, long? fee, string? expectedTotal, bool apply, CancellationToken cancellationToken = default);
}

// Ported from the viniciuscffreitas fork, and extended with the panel's own term buttons (seen in FM27 27.1.1 in
// Norwegian, 08/12/2026). An offer goes through the panel the player's menu opens (as the user's click does): it starts
// at a fee of the game's choosing, its +/− buttons move the fee a step each, "Bruk <DoF>s forslag" fills in the director
// of football's suggestion and "Foreslå vilkår" the selling club's demands (neither sends anything: the inbox and the
// transfer activity stayed as they were), and "Legg inn bud" sends the offer as the panel then stands. The club answers
// in the inbox later.
public class TransferService(ITransferGameClient game, ISaveGuard saveGuard) : ITransferService
{
    // At about a second a press, this keeps a call well under the MCP server's timeout.
    public const int MaxFeeSteps = 100;

    public async Task<Result<TransferOffer>> MakeOfferAsync(
        int playerId, OfferTerms terms, long? fee, string? expectedTotal, bool apply, CancellationToken cancellationToken = default)
    {
        if (terms == OfferTerms.Fee && fee is not > 0)
        {
            return Refuse<TransferOffer>("fee", "The fee is the amount offered, in the game's currency units, above 0.");
        }

        if (terms != OfferTerms.Fee && fee is not null)
        {
            return Refuse<TransferOffer>("fee",
                $"With terms={terms} the panel's button sets the fee: leave fee out, or use terms=Fee to name it.");
        }

        if (terms != OfferTerms.Fee && apply && string.IsNullOrWhiteSpace(expectedTotal))
        {
            return Refuse<TransferOffer>("expectedTotal",
                $"Applying terms={terms} needs expectedTotal: the totalCost a dry run returned, as the user agreed to it. Nothing was sent.");
        }

        try
        {
            if (await game.FindPlayerAsync(playerId, cancellationToken) is not { } player)
            {
                return Result.Fail<TransferOffer>(new EntityDoesNotExistError());
            }

            if (!player.CanMakeOffer)
            {
                return Refuse<TransferOffer>("playerId",
                    $"The game doesn't offer a transfer offer for {player.Name} now ({player.Club ?? "no club"}): he may " +
                    "be one of the club's own players, or an offer for him may be waiting for an answer.");
            }

            var offer = new TransferOffer
            {
                PlayerId = player.Id, PlayerName = player.Name, Club = player.Club, Fee = fee ?? 0, TermsFrom = terms, Applied = apply
            };

            if (!apply && terms == OfferTerms.Fee)
            {
                offer.Notes.Add($"Applying opens the transfer offer panel for {player.Name}, moves its fee with the +/− buttons " +
                                $"from the value the panel starts at to {Money(offer.Fee)}, and sends it only if the panel shows " +
                                "exactly that. The other terms stay as the panel starts them. The starting fee and the " +
                                "director of football's advice come back with it.");
                return Result.Ok(offer);
            }

            // A panel left open by an earlier call or by the user: the new one would take its place unseen.
            if (await game.ReadOfferPanelAsync(cancellationToken) is { } open)
            {
                return Refuse<TransferOffer>("game",
                    $"A transfer offer panel is already open in the game ({open.Player}, {open.Club}): ask the user to " +
                    "send or close it first. Nothing was sent.");
            }

            if (apply)
            {
                var clearance = await saveGuard.PrepareWriteAsync(cancellationToken);

                if (clearance.IsFailed)
                {
                    return Result.Fail<TransferOffer>(clearance.Errors);
                }

                offer.Notes.Add(SaveNote(clearance.Value));
            }

            return await RunPanelAsync(offer, expectedTotal, cancellationToken);
        }
        catch (GameUnavailableException exception)
        {
            return Result.Fail<TransferOffer>(new GameUnavailableError(exception.Message));
        }
        catch (GameRejectedException exception)
        {
            return Refuse<TransferOffer>("game", exception.Message);
        }
    }

    // Opens the panel, sets its terms, and sends them when applying; a dry run (only for terms set by a button) reads
    // them and closes the panel. Whatever stops it closes the panel again, so nothing is left half set in the game.
    private async Task<Result<TransferOffer>> RunPanelAsync(TransferOffer offer, string? expectedTotal, CancellationToken cancellationToken)
    {
        if (await game.OpenOfferPanelAsync(offer.PlayerId, cancellationToken) is not { } panel)
        {
            offer.Notes.Add("The transfer offer panel didn't show, or its fee couldn't be read: nothing was sent. " +
                            await CloseAsync(cancellationToken));
            return Result.Ok(offer);
        }

        if (!IsFor(panel.Player, offer.PlayerName))
        {
            return await RefuseOpenAsync(
                $"The offer panel opened for {panel.Player} ({panel.Club}), not {offer.PlayerName}: nothing was sent.", cancellationToken);
        }

        offer.Club ??= panel.Club;
        offer.StartingFee = panel.Fee;
        offer.Advice = panel.Advice;

        Result<OfferPanel> set;

        try
        {
            set = offer.TermsFrom == OfferTerms.Fee
                ? await MoveFeeAsync(panel, offer.Fee, cancellationToken)
                : await FillInAsync(offer, panel, cancellationToken);
        }
        catch (GameRejectedException exception)
        {
            return await RefuseOpenAsync($"{exception.Message} Nothing was sent.", cancellationToken);
        }

        if (set.IsFailed)
        {
            return await RefuseOpenAsync(set, cancellationToken);
        }

        var ready = set.Value;
        offer.Terms = ready.Terms;
        offer.TransferCost = ready.TransferCost;
        offer.TotalCost = ready.TotalCost;

        if (!offer.Applied)
        {
            offer.Notes.Add($"Nothing was sent. {await CloseAsync(cancellationToken)} Show the user the terms and totalCost; " +
                            $"applying opens the panel again, fills it in the same way, and sends it only if totalCost is " +
                            "then exactly the one passed as expectedTotal (the game can change its terms from one day to the next).");
            return Result.Ok(offer);
        }

        if (offer.TermsFrom != OfferTerms.Fee && !SameAmount(ready.TotalCost, expectedTotal))
        {
            return await RefuseOpenAsync(
                $"The panel's total cost is now {ready.TotalCost ?? "unreadable"}, not {expectedTotal} as agreed: nothing was " +
                "sent. Show the user the new terms with a dry run.", cancellationToken);
        }

        var before = ready.Texts;
        var after = await game.SendOfferAsync(cancellationToken);

        offer.Sent = true;
        offer.Response = after?.Texts.Except(before).ToList() ?? [];
        offer.Notes.Add("The club answers in the inbox, usually within a day or two of the game's calendar: get_inbox and " +
                        "get_transfer_activity. Never send the same offer again while it waits for an answer.");

        return Result.Ok(offer);
    }

    // Presses the panel's button for the terms; refuses when the game shows no such button or the panel doesn't change.
    // The club's demands may be there already: the panel reopens as an earlier offer left it once the club stated them.
    private async Task<Result<OfferPanel>> FillInAsync(TransferOffer offer, OfferPanel panel, CancellationToken cancellationToken)
    {
        if (offer.TermsFrom == OfferTerms.ClubDemands && !panel.CanSuggestTerms)
        {
            if (panel.ShowsAgreedTerms)
            {
                offer.Notes.Add("The club already accepted the terms the panel shows (agreed when its demands were asked " +
                                "for before): these are the terms as it shows them, and applying makes the offer on them.");
                return Result.Ok(panel);
            }

            if (!panel.ShowsClubDemands)
            {
                return Refuse<OfferPanel>("terms", "The panel offers no way to ask for the club's demands now: nothing was sent.");
            }

            offer.Notes.Add("The panel opened with the club's demands already filled in (they were stated for an earlier " +
                            "offer): these are the terms as it shows them.");
            return Result.Ok(panel);
        }

        if (offer.TermsFrom == OfferTerms.DirectorSuggestion && !panel.CanUseDirectorSuggestion)
        {
            return Refuse<OfferPanel>("terms",
                "The panel offers no director of football's suggestion now (it may already be filled in from an earlier " +
                "time): nothing was sent. Use terms=Fee, or ask the user to set the panel in the game.");
        }

        var button = offer.TermsFrom == OfferTerms.ClubDemands ? OfferPanelButton.SuggestTerms : OfferPanelButton.UseDirectorSuggestion;

        if (await game.PressAsync(button, cancellationToken) is not { } after)
        {
            return Refuse<OfferPanel>("game", "The offer panel closed after its button was pressed: nothing was sent.");
        }

        if (after.Texts.SequenceEqual(panel.Texts))
        {
            return Refuse<OfferPanel>("game", $"The panel didn't change after {button}: nothing was sent.");
        }

        return Result.Ok(after);
    }

    // Presses + or − until the panel's fee is the one asked. Refuses when the game stops moving it, when a press goes
    // past it, or when the presses it would take don't fit in one call.
    private async Task<Result<OfferPanel>> MoveFeeAsync(OfferPanel panel, long fee, CancellationToken cancellationToken)
    {
        if (panel.Fee is not { } start)
        {
            return Refuse<OfferPanel>("game", "The offer panel's fee couldn't be read: nothing was sent.");
        }

        var current = start;

        for (var press = 0; current != fee; press++)
        {
            var raise = current < fee;

            if (press == MaxFeeSteps
                || await game.StepFeeAsync(raise, cancellationToken) is not { Fee: { } moved } after
                || moved == current)
            {
                return Refuse<OfferPanel>("fee",
                    $"The panel's buttons stopped at {Money(current)} on the way from {Money(start)} to {Money(fee)}: nothing was sent.");
            }

            var step = Math.Abs(moved - current);

            if (raise ? moved > fee : moved < fee)
            {
                return Refuse<OfferPanel>("fee",
                    $"The panel's buttons move the fee {Money(step)} a press and can't make exactly {Money(fee)} " +
                    $"(it went from {Money(current)} to {Money(moved)}): nothing was sent. Ask for a fee they reach, " +
                    $"from {Money(start)} in steps of {Money(step)}.");
            }

            if (Math.Abs(fee - moved) / step > MaxFeeSteps - press - 1)
            {
                return Refuse<OfferPanel>("fee",
                    $"{Money(fee)} is {Math.Abs(fee - start) / step} presses of {Money(step)} from where the panel " +
                    $"starts ({Money(start)}), more than the {MaxFeeSteps} one call makes: nothing was sent.");
            }

            current = moved;
            panel = after;
        }

        return Result.Ok(panel);
    }

    private async Task<Result<TransferOffer>> RefuseOpenAsync(string reason, CancellationToken cancellationToken)
    {
        return Refuse<TransferOffer>("game", $"{reason} {await CloseAsync(cancellationToken)}");
    }

    private async Task<Result<TransferOffer>> RefuseOpenAsync(ResultBase failed, CancellationToken cancellationToken)
    {
        var close = await CloseAsync(cancellationToken);
        var errors = failed.Errors.Select(error => error is ValidationError validation
            ? (IError)new ValidationError(validation.PropertyName, [.. validation.ErrorMessages.Select(message => $"{message} {close}")])
            : (IError)error);
        return Result.Fail<TransferOffer>(errors);
    }

    // Closes the panel with its own "back" button; says how that went, for the notes.
    private async Task<string> CloseAsync(CancellationToken cancellationToken)
    {
        try
        {
            if (await game.ReadOfferPanelAsync(cancellationToken) is null)
            {
                return "The panel isn't open.";
            }

            return await game.PressAsync(OfferPanelButton.Close, cancellationToken) is null
                ? "The panel was closed."
                : "The panel didn't close: ask the user to close it.";
        }
        catch (Exception exception) when (exception is GameRejectedException or GameUnavailableException)
        {
            return $"The panel couldn't be closed ({exception.Message}): ask the user to close it.";
        }
    }

    // The total as the game writes it, spaces (its no-break spaces too) and case aside.
    private static bool SameAmount(string? shown, string? expected)
    {
        static string Bare(string? text) => new((text ?? string.Empty).Where(c => !char.IsWhiteSpace(c)).ToArray());
        return !string.IsNullOrEmpty(shown) && string.Equals(Bare(shown), Bare(expected), StringComparison.OrdinalIgnoreCase);
    }

    // The panel names the player as the game shows him, e.g. "(Walter)".
    private static bool IsFor(string? shown, string name)
    {
        var bare = shown?.Trim().Trim('(', ')').Trim();
        return !string.IsNullOrEmpty(bare)
               && (name.Contains(bare, StringComparison.OrdinalIgnoreCase) || bare.Contains(name, StringComparison.OrdinalIgnoreCase));
    }

    private static string Money(long amount)
    {
        return amount.ToString(CultureInfo.InvariantCulture);
    }

    private static Result<T> Refuse<T>(string field, string reason)
    {
        return Result.Fail<T>(new ValidationError(field, [reason]));
    }

    private static string SaveNote(SaveClearance save)
    {
        return save.Backup is null
            ? $"Written to the test save '{save.SaveName}', without a copy."
            : $"Checked '{save.SaveName}' ({save.Club}, game date {save.GameDate:yyyy-MM-dd}, version {save.GameVersion}) " +
              $"and copied it to {save.Backup} before writing.";
    }
}
