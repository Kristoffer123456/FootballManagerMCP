using System.Text.Json;
using System.Text.RegularExpressions;
using FootballManager.Application.Exceptions;
using FootballManager.Application.Interfaces;
using FootballManager.Domain.Contracts;
using FootballManager.Domain.Scouting;
using FootballManager.Infrastructure.Constants;
using FootballManager.Infrastructure.Dtos;
using FootballManager.Infrastructure.Dtos.Contracts;

namespace FootballManager.Infrastructure.Clients;

// A player's contract talks with the user's club through the plugin, read on his own record where the scouting lookup
// reaches him: the game's two edit sessions (promises, contract), built for the user's club; reading opens nothing.
// Pressing an agent's button opens the talks' panel from his menu, finds the button in the panel's /ui tree by its
// label and presses it with /click, as TransferBridgeClient does the offer panel's; /closepanel closes it again.
internal sealed partial class ContractTalksBridgeClient(
    GameBridge bridge, IPlayerPlaces places, IScoutingEditorGameClient players, GameDialogs dialogs)
    : IContractTalksGameClient
{
    private static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(300);

    // The panel showed within a few seconds in the game; a press within a frame or two.
    private const int OpenChecks = 30;
    private const int PressChecks = 10;

    // Where each player was found, for the request (the client lives that long): finding him reads lists, a second or
    // two each time, and a change of terms reads and writes his contract dozens of times. Only places that name him by
    // his id are kept; a place in the player search is by index, and the game reorders that list.
    private readonly Dictionary<int, PlayerPlace> _places = [];

    private async Task<PlayerPlace?> PlaceOfAsync(int playerId, CancellationToken cancellationToken)
    {
        if (_places.TryGetValue(playerId, out var known))
        {
            return known;
        }

        var place = await places.PlaceOfAsync(playerId, cancellationToken);

        if (place is not null && place.Path.Contains($"[{GameConstants.UniqueId}={playerId}]", StringComparison.Ordinal))
        {
            _places[playerId] = place;
        }

        return place;
    }

    public async Task<bool> OpenAsync(int playerId, CancellationToken cancellationToken = default)
    {
        // The plugin won't open a panel it opened before and that is still open.
        await CloseAsync(cancellationToken);
        await players.OpenPanelAsync(playerId, PlayerMenuAction.NegotiateContract, ContractTalksConstants.PanelNewsAction, cancellationToken);

        for (var check = 0; check < OpenChecks; check++)
        {
            await Task.Delay(Poll, cancellationToken);

            if (await PanelElementsAsync(cancellationToken) is { } elements && AgentButtons(elements).Any())
            {
                return true;
            }
        }

        return false;
    }

    public async Task<bool> PressAsync(string button, CancellationToken cancellationToken = default)
    {
        if (await PanelElementsAsync(cancellationToken) is not { } elements)
        {
            return false;
        }

        var target = AgentButtons(elements).FirstOrDefault(candidate => elements.Any(element =>
            element.IsWithin(candidate.Path) && element.Text is { } text
            && string.Equals(text.Trim(), button.Trim(), StringComparison.CurrentCultureIgnoreCase)));

        if (target is null)
        {
            return false;
        }

        var before = Texts(elements);

        await bridge.WriteAsync<JsonElement>(
            BridgeQuery.Write(TransferConstants.ClickEndpoint, [("path", target.Path), ("how", TransferConstants.ClickHow)]),
            cancellationToken);

        // The agent answers in the panel a moment after.
        for (var check = 0; check < PressChecks; check++)
        {
            await Task.Delay(Poll, cancellationToken);

            if (await PanelElementsAsync(cancellationToken) is not { } now || !Texts(now).SequenceEqual(before))
            {
                break;
            }
        }

        return true;
    }

    // "Avlys forhandlinger" opens the game's GenericModalDialog ("Er du sikker på at du ønsker å avlyse
    // forhandlingene? ..."); its "Ja" sends EventFmxExitNegotiations to the talks and closes their panel (09/12/2026).
    public Task<DialogAnswer> ConfirmAsync(string confirmation, CancellationToken cancellationToken = default)
    {
        return dialogs.AnswerYesAsync(confirmation, cancellationToken);
    }

    public Task CloseAsync(CancellationToken cancellationToken = default)
    {
        return bridge.WriteAsync<JsonElement>(
            BridgeQuery.Write(ContractTalksConstants.ClosePanelEndpoint, [("name", ContractTalksConstants.PanelName)]),
            cancellationToken);
    }

    public async Task<ContractCashTerm?> ReadCashTermAsync(
        int playerId, ContractCashTermKind kind, CancellationToken cancellationToken = default)
    {
        if (await PlaceOfAsync(playerId, cancellationToken) is not { } place)
        {
            return null;
        }

        var (property, component) = ContractTalksConstants.CashTermOf(kind);
        string[] paths =
        [
            property, $"{component}.{ContractTalksConstants.CashIdentifier}", $"{component}.{ContractTalksConstants.CashSteps}",
            $"{component}.{ContractTalksConstants.ComponentState}", $"{component}.{ContractTalksConstants.ComponentHidden}"
        ];

        var record = await bridge.GetRecordAsync<Dictionary<string, JsonElement>>(
            ForClub(place.ReadAt(ContractTalksConstants.ContractSession)).Props(paths), cancellationToken);

        if (record.Pending is { Count: > 0 } || record.Errors is { Count: > 0 })
        {
            throw new GameUnavailableException($"The game didn't answer the contract's {kind} in time (it may be busy).");
        }

        var value = Read<BridgeValuePairDto>(record.Values, paths[0]);
        var identifier = Read<uint?>(record.Values, paths[1]);
        var steps = Read<BridgeCashStepsDto>(record.Values, paths[2]);
        var state = Read<BridgeComponentStateDto>(record.Values, paths[3]);

        if (value?.PropertyValue is not { } inGameUnit || identifier is not { } id || steps?.ForeignValue?.PropertyValue is not { } amount)
        {
            throw new GameUnavailableException($"The game answered the contract's {kind} without its amount or editor.");
        }

        return new ContractCashTerm
        {
            Kind = kind,
            Identifier = id,
            Value = inGameUnit,
            Amount = ShownAmount(value.DisplayValue) ?? amount,
            Shown = value.DisplayValue,
            CanRaise = steps.CanIncrementValue == true,
            CanLower = steps.CanDecrementValue == true,
            Editable = Read<bool?>(record.Values, paths[4]) != true && state?.IsDisabled != true,
            Warning = Blank(state?.InvalidOrDisabledReason),
            Presets = PresetsOf(steps)
        };
    }

    public async Task SelectCashPresetAsync(
        int playerId, ContractCashTerm term, long preset, CancellationToken cancellationToken = default)
    {
        BridgeQuery target;
        string property;
        string presets;

        if (term.AddOn is { } index)
        {
            target = await AddOnAsync(playerId, index, cancellationToken);
            (property, presets) = (ContractTalksConstants.AddOnCash, ContractTalksConstants.AddOnCashPresets);
        }
        else
        {
            var (termProperty, component) = ContractTalksConstants.CashTermOf(term.Kind);
            target = await SessionAsync(playerId, cancellationToken);
            (property, presets) = (termProperty, $"{component}.{ContractTalksConstants.CashPresets}");
        }

        await bridge.WriteAsync<JsonElement>(
            target.ToWrite(ContractTalksConstants.SetEndpoint,
                ("path", property),
                ("value", $"@{presets}[PropertyValue={Format(preset)}]")),
            cancellationToken);
    }

    // A money term's + and - carry its editor's id; a bonus's or clause's target it and carry nothing.
    public async Task StepCashTermAsync(
        int playerId, ContractCashTerm term, bool raise, CancellationToken cancellationToken = default)
    {
        var step = ("event", raise ? ContractTalksConstants.RaiseEvent : ContractTalksConstants.LowerEvent);

        await bridge.WriteAsync<JsonElement>(
            term.AddOn is { } index
                ? (await AddOnAsync(playerId, index, cancellationToken)).ToWrite(ContractTalksConstants.NativeEndpoint,
                    step, ("data", ContractTalksConstants.NoData), ("template", "none"))
                : (await SessionAsync(playerId, cancellationToken)).ToWrite(ContractTalksConstants.NativeEndpoint,
                    step, ("field", $"Data:u:{Format(term.Identifier)}"), ("template", "none")),
            cancellationToken);
    }

    public async Task<List<ContractAddOnEditor>?> ReadAddOnsAsync(int playerId, CancellationToken cancellationToken = default)
    {
        if (await PlaceOfAsync(playerId, cancellationToken) is not { } place)
        {
            return null;
        }

        var list = await bridge.GetListAsync<BridgeAddOnEditorDto>(
            ForClub(place.ReadList($"{ContractTalksConstants.ContractSession}.{ContractTalksConstants.AddOns}"))
                .Props(ContractTalksConstants.AddOnEditorProperties),
            cancellationToken);

        if (!list.ItemsSent || list.Items.Any(item => item.Pending is { Count: > 0 } || item.Errors is { Count: > 0 }))
        {
            throw new GameUnavailableException("The game didn't answer the contract's bonuses and clauses in time (it may be busy).");
        }

        return list.Items.Select((item, index) => AddOnEditorOf(item.Values, index)).ToList();
    }

    public async Task<List<ContractAddOnOffer>> ReadAddOnOffersAsync(int playerId, CancellationToken cancellationToken = default)
    {
        return (await OfferRowsAsync(playerId, cancellationToken)).Select(row => row.Offer).ToList();
    }

    // The offer is found again where the dropdown holds it now, and its row sent.
    public async Task AddAddOnAsync(int playerId, ContractAddOnOffer offer, CancellationToken cancellationToken = default)
    {
        var row = (await OfferRowsAsync(playerId, cancellationToken))
            .FirstOrDefault(candidate => candidate.Offer.IsClause == offer.IsClause && candidate.Offer.Label == offer.Label);

        if (row.Offer is null)
        {
            throw new GameRejectedException($"The talks no longer offer '{offer.Label}' to be added.");
        }

        await bridge.WriteAsync<JsonElement>(
            (await SessionAsync(playerId, cancellationToken)).ToWrite(ContractTalksConstants.NativeEndpoint,
                ("event", offer.IsClause ? ContractTalksConstants.AddClauseEvent : ContractTalksConstants.AddBonusEvent),
                ("field", $"Data:{row.Row}"),
                ("template", "none")),
            cancellationToken);
    }

    public async Task RemoveAddOnAsync(int playerId, ContractAddOnEditor addOn, CancellationToken cancellationToken = default)
    {
        await bridge.WriteAsync<JsonElement>(
            (await AddOnAsync(playerId, addOn.Index, cancellationToken)).ToWrite(ContractTalksConstants.NativeEndpoint,
                ("event", ContractTalksConstants.RemoveAddOnEvent),
                ("data", ContractTalksConstants.NoData),
                ("template", "none")),
            cancellationToken);
    }

    public async Task SetAddOnConditionAsync(
        int playerId, ContractAddOnEditor addOn, long condition, CancellationToken cancellationToken = default)
    {
        await bridge.WriteAsync<JsonElement>(
            (await AddOnAsync(playerId, addOn.Index, cancellationToken)).ToWrite(ContractTalksConstants.SetEndpoint,
                ("path", ContractTalksConstants.AddOnNumber),
                ("value", $"@{ContractTalksConstants.AddOnPossibleNumbers}[PropertyValue={Format(condition)}].RowData")),
            cancellationToken);
    }

    // A bonus or clause by its place in the contract's list, which the writes to it address.
    private async Task<BridgeQuery> AddOnAsync(int playerId, int index, CancellationToken cancellationToken)
    {
        var place = await PlaceOfAsync(playerId, cancellationToken)
                    ?? throw new GameUnavailableException("The player is no longer in any list the tools read.");
        return ForClub(place.ReadAt($"{ContractTalksConstants.ContractSession}.{ContractTalksConstants.AddOns}[{Format(index)}]"));
    }

    private static ContractAddOnEditor AddOnEditorOf(BridgeAddOnEditorDto addOn, int index)
    {
        var steps = addOn.CashSteps;
        ContractCashTerm? cash = null;

        if (addOn.Cash?.PropertyValue is { } value && steps?.ForeignValue?.PropertyValue is { } amount)
        {
            cash = new ContractCashTerm
            {
                Kind = ContractCashTermKind.AddOn,
                AddOn = index,
                Value = value,
                Amount = ShownAmount(addOn.Cash.DisplayValue) ?? amount,
                Shown = addOn.Cash.DisplayValue,
                CanRaise = steps.CanIncrementValue == true,
                CanLower = steps.CanDecrementValue == true,
                Editable = addOn.State?.IsDisabled != true,
                Warning = Blank(addOn.State?.InvalidOrDisabledReason),
                Presets = PresetsOf(steps)
            };
        }

        return new ContractAddOnEditor
        {
            Index = index,
            Name = addOn.Name ?? "",
            Condition = Blank(addOn.Number?.DisplayValue),
            CanBeRemoved = addOn.CanBeRemoved == true,
            Cash = cash,
            Conditions = (addOn.Numbers ?? [])
                .Select(option => option?.RowData)
                .Where(row => row?.PropertyValue is not null)
                .Select(row => new ContractAddOnCondition { Value = row!.PropertyValue!.Value, Shown = row.DisplayValue })
                .ToList(),
            Lock = LockOf(addOn.Lock, addOn.State)
        };
    }

    // A padlock: where it stands, and the locks its dropdown offers ("Fjern og ekskluder" left out: it removes).
    internal static ContractLock LockOf(int? current, BridgeComponentStateDto? state)
    {
        return new ContractLock
        {
            Current = ContractTermLocks.Of(current),
            Allowed = (state?.PossibleLockStatuses ?? [])
                .Select(row => ContractTermLocks.Of(row?.RowData))
                .OfType<ContractTermLock>()
                .Distinct()
                .ToList(),
            Editable = state?.DisableLock != true
        };
    }

    public async Task<ContractLock?> ReadLockAsync(int playerId, ContractMainTerm term, CancellationToken cancellationToken = default)
    {
        if (await PlaceOfAsync(playerId, cancellationToken) is not { } place)
        {
            return null;
        }

        var (property, component) = ContractTalksConstants.LockOf(term);
        string[] paths = [property, $"{component}.{ContractTalksConstants.ComponentState}"];
        var record = await bridge.GetRecordAsync<Dictionary<string, JsonElement>>(
            ForClub(place.ReadAt(ContractTalksConstants.ContractSession)).Props(paths), cancellationToken);

        if (record.Pending is { Count: > 0 } || record.Errors is { Count: > 0 })
        {
            throw new GameUnavailableException($"The game didn't answer the padlock on the contract's {term} in time (it may be busy).");
        }

        return LockOf(Read<int?>(record.Values, paths[0]), Read<BridgeComponentStateDto>(record.Values, paths[1]));
    }

    public async Task SetLockAsync(
        int playerId, ContractMainTerm term, ContractTermLock value, CancellationToken cancellationToken = default)
    {
        await bridge.WriteAsync<JsonElement>(
            (await SessionAsync(playerId, cancellationToken)).ToWrite(ContractTalksConstants.SetEndpoint,
                ("path", ContractTalksConstants.LockOf(term).Property),
                ("value", Format((int)value))),
            cancellationToken);
    }

    public async Task SetAddOnLockAsync(
        int playerId, ContractAddOnEditor addOn, ContractTermLock value, CancellationToken cancellationToken = default)
    {
        await bridge.WriteAsync<JsonElement>(
            (await AddOnAsync(playerId, addOn.Index, cancellationToken)).ToWrite(ContractTalksConstants.SetEndpoint,
                ("path", ContractTalksConstants.AddOnLock),
                ("value", Format((int)value))),
            cancellationToken);
    }

    private static List<ContractCashPreset> PresetsOf(BridgeCashStepsDto steps)
    {
        return (steps.IntervalValues ?? [])
            .Where(preset => preset?.PropertyValue is not null)
            .Select(preset => new ContractCashPreset
            {
                Value = preset!.PropertyValue!.Value, Shown = preset.DisplayValue, Amount = ShownAmount(preset.DisplayValue)
            })
            .ToList();
    }

    // The amount a money term shows when it is written out in full ("Kr 745 000 p/å", "£6,500 p/w", "€1.250", "Kr 0");
    // null when it is shortened ("Kr 1,2 mill.", "€1.5M") or holds more than one number ("£1.25", a decimal). A preset can leave what the game shows apart from the
    // amount its steps reckon with, and the shown one is what the contract holds to the user.
    internal static long? ShownAmount(string? shown)
    {
        if (string.IsNullOrWhiteSpace(shown) || ShortenedAmount().IsMatch(shown))
        {
            return null;
        }

        var numbers = WrittenAmount().Matches(shown);
        return numbers.Count == 1 && long.TryParse(DigitsOnly().Replace(numbers[0].Value, ""), out var amount) ? amount : null;
    }

    [GeneratedRegex(@"\d\s*(?:k|m|bn|mill|mrd|mil|mi)\b", RegexOptions.IgnoreCase)]
    private static partial Regex ShortenedAmount();

    // Thousands set apart by a space (a no-break one in Norwegian), a comma (English) or a point (German), never more
    // than three digits after one.
    [GeneratedRegex(@"\d{1,3}(?:[ \u00A0\u202F,.]\d{3})+(?!\d)|\d+")]
    private static partial Regex WrittenAmount();

    [GeneratedRegex(@"\D")]
    private static partial Regex DigitsOnly();

    // The bonuses and clauses the talks list to be added, each with the path to the dropdown row picking it sends.
    private async Task<List<(ContractAddOnOffer Offer, string Row)>> OfferRowsAsync(int playerId, CancellationToken cancellationToken)
    {
        var record = await bridge.GetRecordAsync<BridgeAddOnOffersDto>(
            (await SessionAsync(playerId, cancellationToken)).Props(ContractTalksConstants.AddOnOfferProperties), cancellationToken);

        if (record.Pending is { Count: > 0 } || record.Errors is { Count: > 0 })
        {
            throw new GameUnavailableException("The game didn't answer the bonuses and clauses that can be added in time (it may be busy).");
        }

        return OfferRows(record.Values.BonusesCanAdd, ContractTalksConstants.BonusesCanAdd, isClause: false)
            .Concat(OfferRows(record.Values.ClausesCanAdd, ContractTalksConstants.ClausesCanAdd, isClause: true))
            .ToList();
    }

    // A dropdown's top entries are found by their label, the entries of a group below them by their place in it.
    internal static IEnumerable<(ContractAddOnOffer Offer, string Row)> OfferRows(
        IEnumerable<BridgeLabelDto?>? entries, string list, bool isClause)
    {
        foreach (var entry in entries ?? [])
        {
            var top = (entry?.RowData ?? entry)?.DisplayValue;

            if (entry is null || string.IsNullOrWhiteSpace(top))
            {
                continue;
            }

            foreach (var row in OfferRows(entry, $"@{list}[DisplayValue={top}]", null, false, null, isClause))
            {
                yield return row;
            }
        }
    }

    // An entry, or the entries of the group it is, labelled as Labels does; greyed-out ones too, with the game's reason
    // (theirs, or their group's).
    private static IEnumerable<(ContractAddOnOffer Offer, string Row)> OfferRows(
        BridgeLabelDto entry, string at, string? group, bool disabled, string? hint, bool isClause)
    {
        var shown = entry.RowData ?? entry;
        var children = entry.ChildList ?? shown.ChildList;
        disabled |= entry.Disabled == true;
        hint = (entry.Disabled == true ? Blank(entry.Hint) : null) ?? hint;

        if (children is { Count: > 0 })
        {
            var below = entry.ChildList is not null ? $"{at}.ChildList" : $"{at}.RowData.ChildList";

            for (var place = 0; place < children.Count; place++)
            {
                if (children[place] is not { } child)
                {
                    continue;
                }

                foreach (var row in OfferRows(child, $"{below}.{Format(place)}", shown.DisplayValue, disabled, hint, isClause))
                {
                    yield return row;
                }
            }

            yield break;
        }

        if (string.IsNullOrWhiteSpace(shown.DisplayValue))
        {
            yield break;
        }

        var offer = new ContractAddOnOffer
        {
            Label = group is null ? shown.DisplayValue : $"{group}: {shown.DisplayValue}",
            IsClause = isClause,
            Disabled = disabled,
            Hint = disabled ? hint : null
        };

        // A pick sends the row, its label with its value: the value alone is read as another bonus or clause.
        yield return (offer, entry.RowData is null ? at : $"{at}.RowData");
    }

    public async Task<bool> SetLengthAsync(int playerId, string length, CancellationToken cancellationToken = default)
    {
        var session = await SessionAsync(playerId, cancellationToken);
        var record = await bridge.GetRecordAsync<Dictionary<string, JsonElement>>(
            session.Props([ContractTalksConstants.LengthOptions]), cancellationToken);
        var offered = Read<List<BridgeValuePairDto?>>(record.Values, ContractTalksConstants.LengthOptions) ?? [];
        var option = offered.FirstOrDefault(candidate => candidate?.PropertyValue is not null && Spaced(candidate.DisplayValue) == Spaced(length));

        if (option is null)
        {
            return false;
        }

        await bridge.WriteAsync<JsonElement>(
            session.ToWrite(ContractTalksConstants.SetEndpoint,
                ("path", ContractTalksConstants.Length),
                ("value", $"@{ContractTalksConstants.LengthOptions}[PropertyValue={Format(option.PropertyValue!.Value)}]")),
            cancellationToken);
        return true;
    }

    // His contract session, for the user's club: what the talks' editors write to.
    private async Task<BridgeQuery> SessionAsync(int playerId, CancellationToken cancellationToken)
    {
        var place = await PlaceOfAsync(playerId, cancellationToken)
                    ?? throw new GameUnavailableException("The player is no longer in any list the tools read.");
        return ForClub(place.ReadAt(ContractTalksConstants.ContractSession));
    }

    private static T? Read<T>(Dictionary<string, JsonElement> values, string path)
    {
        return values.TryGetValue(path, out var element) && element.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined)
            ? element.Deserialize<T>()
            : default;
    }

    private static string Format(long number)
    {
        return number.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    // The game's money and dates have no-break spaces.
    private static string Spaced(string? text)
    {
        return string.Join(' ', (text ?? "").Replace(' ', ' ').Replace(' ', ' ')
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    // The panel's elements on screen, or null when it isn't open.
    private async Task<List<UiElementLine>?> PanelElementsAsync(CancellationToken cancellationToken)
    {
        var elements = (await bridge.GetTextAsync(TransferConstants.UiPath, cancellationToken))
            .Split('\n')
            .Select(UiElementLine.Parse)
            .OfType<UiElementLine>()
            .ToList();

        var root = elements.FirstOrDefault(element =>
            element.Type == ContractTalksConstants.Panel && element.IsShown && element.Classes.Contains(TransferConstants.ShownPanel));

        return root is null ? null : elements.Where(element => element.IsWithin(root.Path) && element.IsShown).ToList();
    }

    // The agent's buttons: those in the panel's SpeakTo container, not the panel's own.
    private static IEnumerable<UiElementLine> AgentButtons(List<UiElementLine> elements)
    {
        var containers = elements.Where(element => element.Type == ContractTalksConstants.AgentContainer).ToList();

        return elements.Where(element =>
            element.Type == TransferConstants.PanelButton && containers.Any(container => element.IsWithin(container.Path)));
    }

    private static List<string> Texts(List<UiElementLine> elements)
    {
        return elements.Where(element => !string.IsNullOrWhiteSpace(element.Text)).Select(element => element.Text!).ToList();
    }

    public async Task<ContractTalks?> ReadAsync(int playerId, CancellationToken cancellationToken = default)
    {
        if (await PlaceOfAsync(playerId, cancellationToken) is not { } place)
        {
            return null;
        }

        var player = (await bridge.GetRecordAsync<BridgeTalksPlayerDto>(
            place.Read().WithHumanAndTeam().Props(ContractTalksConstants.PlayerProperties), cancellationToken)).Values;

        if (player.Id != playerId)
        {
            return null;
        }

        var promises = Answered(await bridge.GetRecordAsync<BridgePromisesSessionDto>(
            ForClub(place.ReadAt(ContractTalksConstants.PromisesSession)).Props(ContractTalksConstants.PromisesProperties),
            cancellationToken), "promises");

        var promiseRows = await bridge.GetListAsync<BridgeTalksPromiseDto>(
            ForClub(place.ReadList($"{ContractTalksConstants.PromisesSession}.{ContractTalksConstants.Promises}"))
                .Props(ContractTalksConstants.PromiseProperties),
            cancellationToken);

        var contract = Answered(await bridge.GetRecordAsync<BridgeContractSessionDto>(
            ForClub(place.ReadAt(ContractTalksConstants.ContractSession)).Props(ContractTalksConstants.ContractProperties),
            cancellationToken), "contract");

        var addOns = await bridge.GetListAsync<BridgeAddOnDto>(
            ForClub(place.ReadList($"{ContractTalksConstants.ContractSession}.{ContractTalksConstants.AddOns}"))
                .Props(ContractTalksConstants.AddOnProperties),
            cancellationToken);

        return new ContractTalks
        {
            PlayerId = playerId,
            Name = player.Name ?? "",
            RequiresPromises = player.RequiresPromises,
            PromisesAgreed = contract.PromisesAgreed,
            Willing = promises.Willing,
            Willingness = Blank(promises.Willingness),
            PromisesAgent = AgentOf(promises.SpeakTo, promises.Patience),
            PlayingTime = promises.PlayingTime?.DisplayValue,
            Promises = promiseRows.Items.Select(item => PromiseOf(item.Values)).OfType<ContractPromise>().ToList(),
            PromisesCanAdd = Labels(promises.PromisesCanAdd),
            ContractAgent = AgentOf(contract.SpeakTo, contract.Patience),
            Terms = TermsOf(contract, addOns)
        };
    }

    // The sessions are built for a club: the user's, as the game's own panel passes it.
    private static BridgeQuery ForClub(BridgeQuery query)
    {
        return query.WithHumanAndTeam().Ref(ContractTalksConstants.BuyingClub, ContractTalksConstants.BuyingClubPath);
    }

    // A session whose agent the game didn't answer is unknown, not a session without talk.
    private static T Answered<T>(BridgeRecordDto<T> record, string stage) where T : new()
    {
        if (record.Pending?.Contains(ContractTalksConstants.SpeakTo) == true)
        {
            throw new GameUnavailableException($"The game didn't answer the {stage} talks in time (it may be busy).");
        }

        if (record.Errors?.TryGetValue(ContractTalksConstants.SpeakTo, out var error) == true)
        {
            throw new GameUnavailableException($"The game failed to read the {stage} talks: {error}");
        }

        return record.Values;
    }

    private static ContractTalksAgent? AgentOf(BridgeTalksSpeakToDto? speakTo, BridgePatienceDto? patience)
    {
        if (speakTo is null)
        {
            return null;
        }

        return new ContractTalksAgent
        {
            Lines = (speakTo.PrimaryNpcWithActions?.SpeechBubbleHistory ?? [])
                .Where(line => !string.IsNullOrWhiteSpace(line?.DisplayString))
                .Select(line => new ContractTalksLine { FromManager = line!.IsHuman == true, Text = line.DisplayString! })
                .ToList(),
            Actions = (speakTo.ActionsForButtonsList ?? [])
                .Where(action => !string.IsNullOrWhiteSpace(action?.ActionTitle))
                .Select(action => new ContractTalksAction
                {
                    Title = action!.ActionTitle!,
                    Enabled = action.IsDisabled != true,
                    Recommended = action.Recommended == true,
                    EndsTalks = action.IsExitButton == true,
                    Confirmation = Blank(action.ConfirmationDialogData?.Description)
                })
                .ToList(),
            Patience = patience?.NegotiationPatienceValue
        };
    }

    private static ContractPromise? PromiseOf(BridgeTalksPromiseDto row)
    {
        if (string.IsNullOrWhiteSpace(row.Name))
        {
            return null;
        }

        return new ContractPromise
        {
            Name = row.Name,
            Value = row.Value?.DisplayValue,
            RequiresValue = row.RequiresValue == true,
            Notes = Blank(row.Notes),
            CanBeRemoved = row.CanBeRemoved == true,
            Options = Labels(row.Options)
        };
    }

    private static ContractTerms TermsOf(BridgeContractSessionDto contract, BridgeListDto<BridgeAddOnDto> addOns)
    {
        return new ContractTerms
        {
            Wage = contract.Wage?.DisplayValue,
            Length = contract.Length?.DisplayValue,
            LengthOptions = Labels(contract.LengthComponent?.PossibleValues),
            LoyaltyBonus = contract.LoyaltyBonus?.DisplayValue,
            AgentFee = contract.AgentFee?.DisplayValue,
            WageLock = ContractTermLocks.Of(contract.WageLock),
            LengthLock = ContractTermLocks.Of(contract.LengthLock),
            LoyaltyBonusLock = ContractTermLocks.Of(contract.LoyaltyBonusLock),
            AgentFeeLock = ContractTermLocks.Of(contract.AgentFeeLock),
            AddOns = addOns.Items
                .Select(item => item.Values)
                .Where(addOn => !string.IsNullOrWhiteSpace(addOn.Name))
                .Select(addOn => new ContractAddOn
                {
                    Name = addOn.Name!,
                    Value = addOn.Cash?.DisplayValue,
                    Condition = Blank(addOn.Number?.DisplayValue),
                    CanBeRemoved = addOn.CanBeRemoved == true,
                    Lock = ContractTermLocks.Of(addOn.Lock)
                })
                .ToList(),
            AnnualValue = contract.AnnualValue,
            WageBudgetImpact = contract.WageBudgetImpact,
            WageRank = contract.WageRank,
            YearlyWageRise = Blank(contract.YearlyWageRise),
            RemainingWageBudget = contract.RemainingWageBudget,
            AverageWageForPlayingTime = contract.AverageWageForPlayingTime,
            KeyInformation = (contract.KeyInformation ?? []).OfType<string>().Where(line => line.Length > 0).ToList(),
            BonusesCanAdd = Labels(contract.BonusesCanAdd),
            ClausesCanAdd = Labels(contract.ClausesCanAdd)
        };
    }

    // The entries that can be picked, "group: entry" for a group's: greyed-out entries (already in, or not allowed)
    // are left out.
    internal static List<string> Labels(IEnumerable<BridgeLabelDto?>? entries, string? group = null)
    {
        var labels = new List<string>();

        foreach (var entry in entries ?? [])
        {
            if (entry is null || entry.Disabled == true)
            {
                continue;
            }

            var shown = entry.RowData ?? entry;
            var label = shown.DisplayValue;
            var children = entry.ChildList ?? shown.ChildList;

            if (children is { Count: > 0 })
            {
                labels.AddRange(Labels(children, label));
            }
            else if (!string.IsNullOrWhiteSpace(label))
            {
                labels.Add(group is null ? label : $"{group}: {label}");
            }
        }

        return labels;
    }

    private static string? Blank(string? text)
    {
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }
}
