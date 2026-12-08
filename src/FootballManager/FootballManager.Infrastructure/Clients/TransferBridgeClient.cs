using System.Globalization;
using System.Text.Json;
using FootballManager.Application.Exceptions;
using FootballManager.Application.Interfaces;
using FootballManager.Domain.Scouting;
using FootballManager.Domain.Transfers;
using FootballManager.Infrastructure.Constants;

namespace FootballManager.Infrastructure.Clients;

// Transfer offers through the MCPFM plugin (ported from the viniciuscffreitas fork): the player is found, and his menu
// read and run, as the scouting tools do; the panel it opens is read from the /ui tree and its buttons pressed with
// /click. The panel takes a moment to show and to take a press, so each step waits for it to change.
internal sealed class TransferBridgeClient(GameBridge bridge, IScoutingEditorGameClient players) : ITransferGameClient
{
    private static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(300);

    // The panel showed within a few seconds in the game; a press within a frame or two.
    private const int OpenChecks = 30;
    private const int PressChecks = 10;

    public async Task<TransferTarget?> FindPlayerAsync(int playerId, CancellationToken cancellationToken = default)
    {
        if ((await players.FindPlayersAsync([playerId], cancellationToken)).GetValueOrDefault(playerId) is not { } player)
        {
            return null;
        }

        var offered = await players.GetOfferedActionsAsync(playerId, cancellationToken);

        return new TransferTarget
        {
            Id = player.Id,
            Name = player.Name,
            Club = player.Club,
            CanMakeOffer = offered.Contains(PlayerMenuAction.MakeOffer),
            CanNegotiateContract = offered.Contains(PlayerMenuAction.NegotiateContract)
        };
    }

    public async Task<OfferPanel?> ReadOfferPanelAsync(CancellationToken cancellationToken = default)
    {
        return OfferPanel(await PanelElementsAsync(TransferConstants.OfferPanel, cancellationToken));
    }

    // The panel shows before its fee is bound: the fee counts once two reads in a row agree (and agree with what the
    // combobox shows, see Fee).
    public async Task<OfferPanel?> OpenOfferPanelAsync(int playerId, CancellationToken cancellationToken = default)
    {
        await players.OpenPanelAsync(playerId, PlayerMenuAction.MakeOffer, TransferConstants.OfferPanelAction, cancellationToken);

        long? previous = null;

        for (var check = 0; check < OpenChecks; check++)
        {
            await Task.Delay(Poll, cancellationToken);

            var panel = await ReadOfferPanelAsync(cancellationToken);

            if (panel is { Fee: { } fee } && fee == previous)
            {
                return panel;
            }

            previous = panel?.Fee;
        }

        return null;
    }

    public async Task<OfferPanel?> StepFeeAsync(bool raise, CancellationToken cancellationToken = default)
    {
        var elements = await PanelElementsAsync(TransferConstants.OfferPanel, cancellationToken)
            ?? throw new GameRejectedException("No transfer offer panel is open.");
        var before = OfferPanel(elements)!;
        var fee = FeeBox(elements) ?? throw new GameRejectedException("The offer panel shows no fee.");
        var button = elements.FirstOrDefault(element =>
                         element.IsWithin(fee.Path)
                         && element.Classes.Contains(raise ? TransferConstants.RaiseButton : TransferConstants.LowerButton))
                     ?? throw new GameRejectedException($"The offer panel's fee has no {(raise ? "+" : "−")} button.");

        await ClickAsync(button.Path, cancellationToken);

        for (var check = 0; check < PressChecks; check++)
        {
            await Task.Delay(Poll, cancellationToken);

            if (await ReadOfferPanelAsync(cancellationToken) is not { } now)
            {
                return null;
            }

            if (now.Fee != before.Fee)
            {
                return now;
            }
        }

        return before;
    }

    public async Task<OfferPanel?> PressAsync(OfferPanelButton button, CancellationToken cancellationToken = default)
    {
        var elements = await PanelElementsAsync(TransferConstants.OfferPanel, cancellationToken)
            ?? throw new GameRejectedException("No transfer offer panel is open.");
        var target = button switch
        {
            OfferPanelButton.SuggestTerms => PanelButton(elements, TransferConstants.SuggestTerms),
            OfferPanelButton.UseDirectorSuggestion => ButtonWhere(elements, TransferConstants.PanelButton,
                text => TransferConstants.UseDirectorSuggestion.IsMatch(text)),
            OfferPanelButton.Close => await PanelElementsAsync(TransferConstants.TitleBar, cancellationToken) is { } titleBar
                ? titleBar.FirstOrDefault(element => element.Type == TransferConstants.BackButton)
                : null,
            _ => throw new ArgumentOutOfRangeException(nameof(button), button, null)
        } ?? throw new GameRejectedException($"The offer panel shows no button for {button} now.");
        var before = OfferPanel(elements)!;

        await ClickAsync(target.Path, cancellationToken);

        // The panel fills in, or closes, a moment after.
        OfferPanel? now = before;

        for (var check = 0; check < PressChecks && now is not null && now.Texts.SequenceEqual(before.Texts); check++)
        {
            await Task.Delay(Poll, cancellationToken);
            now = await ReadOfferPanelAsync(cancellationToken);
        }

        return now;
    }

    public async Task<OfferPanel?> SendOfferAsync(CancellationToken cancellationToken = default)
    {
        var elements = await PanelElementsAsync(TransferConstants.OfferPanel, cancellationToken)
            ?? throw new GameRejectedException("No transfer offer panel is open.");
        var send = PanelButton(elements, TransferConstants.MakeOffer)
                   ?? throw new GameRejectedException(
                       $"The offer panel has no button labelled {string.Join(" or ", TransferConstants.MakeOffer.Select(label => $"'{label}'"))}: " +
                       "nothing was sent. The panel is left open: ask the user to send or close it.");
        var before = OfferPanel(elements)!;

        await ClickAsync(send.Path, cancellationToken);

        // The answer shows in the panel a moment after: wait until it changes, or closes.
        OfferPanel? now = before;

        for (var check = 0; check < PressChecks && now is not null && now.Texts.SequenceEqual(before.Texts); check++)
        {
            await Task.Delay(Poll, cancellationToken);
            now = await ReadOfferPanelAsync(cancellationToken);
        }

        return now;
    }

    // The panel's elements on screen, the panel first, or null when it isn't open.
    private async Task<List<UiElementLine>?> PanelElementsAsync(string panel, CancellationToken cancellationToken)
    {
        var elements = (await bridge.GetTextAsync(TransferConstants.UiPath, cancellationToken))
            .Split('\n')
            .Select(UiElementLine.Parse)
            .OfType<UiElementLine>()
            .ToList();

        var root = elements.FirstOrDefault(element =>
            element.Type == panel && element.IsShown && element.Classes.Contains(TransferConstants.ShownPanel));

        // The fee's field lies under the preview the panel shows: keep it, with what's on screen.
        return root is null
            ? null
            : elements.Where(element => element.IsWithin(root.Path) && (element.IsShown || element.Type == TransferConstants.FeeText)).ToList();
    }

    private static OfferPanel? OfferPanel(List<UiElementLine>? elements)
    {
        if (elements is null)
        {
            return null;
        }

        return new OfferPanel
        {
            Club = TextOf(elements, TransferConstants.OfferClub),
            Player = TextOf(elements, TransferConstants.OfferPlayer),
            Fee = Fee(elements),
            Advice = SpeakerLines(elements),
            CanSuggestTerms = PanelButton(elements, TransferConstants.SuggestTerms) is not null,
            CanUseDirectorSuggestion = ButtonWhere(elements, TransferConstants.PanelButton,
                text => TransferConstants.UseDirectorSuggestion.IsMatch(text)) is not null,
            ShowsClubDemands = PanelButton(elements, TransferConstants.AcceptDemands) is not null,
            ShowsAgreedTerms = PanelButton(elements, TransferConstants.WithdrawOffer) is not null,
            Terms = Terms(elements),
            TransferCost = TextOf(elements, TransferConstants.TransferCost),
            TotalCost = TextOf(elements, TransferConstants.TotalCost),
            Texts = Texts(elements)
        };
    }

    // The offer's fee: the panel's first combobox.
    private static UiElementLine? FeeBox(List<UiElementLine> elements)
    {
        return elements.FirstOrDefault(element => element.Type.StartsWith(TransferConstants.Combobox, StringComparison.Ordinal));
    }

    // The number in the fee combobox's own field ("1000000"), only while it is what the combobox shows ("Kr 1 mill"):
    // while the panel binds, the field can still hold another number than the one on screen.
    internal static long? Fee(List<UiElementLine> elements)
    {
        if (FeeBox(elements) is not { } box
            || elements.FirstOrDefault(element => element.IsWithin(box.Path) && element.Type == TransferConstants.FeeField) is not { } field
            || elements.FirstOrDefault(element => element.IsWithin(field.Path) && element.Type == TransferConstants.FeeText) is not { } text
            || !long.TryParse(text.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var fee))
        {
            return null;
        }

        var preview = elements.FirstOrDefault(element => element.IsWithin(box.Path)
                                                         && element.Classes.Contains(TransferConstants.FeePreview)
                                                         && element.Text is not null);

        return preview is not null && Shows(preview.Text!, fee) ? fee : null;
    }

    // Whether a short amount as the game writes it ("Kr 1,05 mill", "Kr 990k", "R$1.05 MI") is the fee, to its
    // rounding. One it doesn't write that way can't be checked, and passes.
    internal static bool Shows(string preview, long fee)
    {
        var match = TransferConstants.ShortAmount.Match(preview);
        var digits = match.Groups["number"].Value.Replace(',', '.');

        if (!match.Success
            || !decimal.TryParse(digits, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number))
        {
            return true;
        }

        var unit = TransferConstants.Millions.Contains(match.Groups["unit"].Value) ? 1_000_000m : 1_000m;
        var decimals = digits.Split('.').ElementAtOrDefault(1)?.Length ?? 0;
        var halfStep = unit / (decimal)Math.Pow(10, decimals) / 2;

        return Math.Abs(number * unit - fee) <= halfStep;
    }

    // What the staff member beside the panel says (the director of football on an offer): the texts of the block
    // that holds his name and the panel's first own button, but for his name, his job and the buttons. On FM27 the
    // column is no named container: the block is the deepest one both lie under. Other staff (an assistant's advice)
    // sit in blocks of their own, left out.
    internal static List<string> SpeakerLines(List<UiElementLine> elements)
    {
        var name = elements.FirstOrDefault(element => element.Type == TransferConstants.SpeakerName && element.IsShown);
        var firstButton = elements.FirstOrDefault(element => element.Type == TransferConstants.PanelButton && element.IsShown);

        if (name is null || firstButton is null)
        {
            return [];
        }

        var block = string.Join('/', name.Path.Split('/').Zip(firstButton.Path.Split('/'))
            .TakeWhile(pair => pair.First == pair.Second).Select(pair => pair.First));
        var buttons = elements.Where(element => element.Type == TransferConstants.PanelButton).ToList();

        return elements
            .Where(element => element.IsWithin(block)
                              && element.IsShown
                              && !string.IsNullOrWhiteSpace(element.Text)
                              && element.Type != TransferConstants.SpeakerName
                              && element.Type != TransferConstants.SpeakerJob
                              && !buttons.Any(button => element.IsWithin(button.Path)))
            .Select(element => element.Text!)
            .Distinct()
            .ToList();
    }

    // Each line's label and the texts of its row but the label and its buttons: "Sum" => "Kr 12mill | 12000000".
    internal static List<OfferTerm> Terms(List<UiElementLine> elements)
    {
        var buttons = elements.Where(element => element.IsButton).ToList();
        var terms = new List<OfferTerm>();

        foreach (var label in elements.Where(element => element.Type == TransferConstants.TermLabel
                                                       && element.Classes.Contains(TransferConstants.TermLabelClass)
                                                       && element.IsShown
                                                       && !string.IsNullOrWhiteSpace(element.Text)))
        {
            var segments = label.Path.Split('/');
            var row = string.Join('/', segments.Take(Math.Max(1, segments.Length - TransferConstants.TermRowLevels)));
            var values = elements
                .Where(element => element.IsWithin(row)
                                  && element != label
                                  && !string.IsNullOrWhiteSpace(element.Text)
                                  && !buttons.Any(button => element.IsWithin(button.Path)))
                .Select(element => element.Text!)
                .Distinct()
                .ToList();

            terms.Add(new OfferTerm { Label = label.Text!, Value = values.Count > 0 ? string.Join(" | ", values) : null });
        }

        return terms;
    }

    // A button of that type on screen whose text (its own, or a text within it) passes the test.
    private static UiElementLine? ButtonWhere(List<UiElementLine> elements, string type, Func<string, bool> matches)
    {
        return elements
            .Where(element => element.Type == type && element.IsShown)
            .FirstOrDefault(button => elements.Any(element =>
                element.IsWithin(button.Path) && element.Text is { } text && matches(text.Trim())));
    }

    // One of the panel's own buttons by its label in any of the languages known.
    private static UiElementLine? PanelButton(List<UiElementLine> elements, IReadOnlyCollection<string> labels)
    {
        return elements
            .Where(element => element.Type == TransferConstants.PanelButton && element.IsShown)
            .FirstOrDefault(button => elements.Any(element =>
                element.IsWithin(button.Path) && element.Text is { } text
                && labels.Any(label => string.Equals(text.Trim(), label, StringComparison.CurrentCultureIgnoreCase))));
    }

    private static string? TextOf(List<UiElementLine> elements, string type)
    {
        return elements.FirstOrDefault(element => element.Type == type && element.IsShown)?.Text;
    }

    private static List<string> Texts(List<UiElementLine> elements)
    {
        return elements
            .Where(element => element.IsShown && !string.IsNullOrWhiteSpace(element.Text))
            .Select(element => element.Text!)
            .Distinct()
            .ToList();
    }

    private Task<JsonElement> ClickAsync(string path, CancellationToken cancellationToken)
    {
        return bridge.WriteAsync<JsonElement>(
            BridgeQuery.Write(TransferConstants.ClickEndpoint, [("path", path), ("how", TransferConstants.ClickHow)]),
            cancellationToken);
    }
}
