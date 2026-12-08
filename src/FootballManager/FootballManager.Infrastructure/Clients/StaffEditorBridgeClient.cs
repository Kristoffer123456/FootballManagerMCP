using System.Globalization;
using System.Text.Json;
using FootballManager.Application.Exceptions;
using FootballManager.Application.Interfaces;
using FootballManager.Domain.Scouting;
using FootballManager.Domain.Staff;
using FootballManager.Infrastructure.Constants;
using FootballManager.Infrastructure.Dtos.Scouting;
using FootballManager.Infrastructure.Dtos.Staff;
using Mapster;

namespace FootballManager.Infrastructure.Clients;

// Staff menus through the MCPFM plugin, as the game builds them for its screens (ported from the viniciuscffreitas
// fork): game.Actions lists the actions the "Records" (a staff member's item in the first team's staff list, or the
// club) offer, keyed by the game's action id; game.Action is one of them, its Items the entries.
//
// An entry is sent as the player menus' verified FM27 path does (ScoutingEditorBridgeClient.ClickMenuEntryAsync): /native
// with EventFmxDoAction and the entry's ActionData, which is what the game's screen sends once its own confirmation is
// answered "Yes", so no dialog follows. The fork also sent entries without an event (ones that open a panel or dialog,
// e.g. a contract offer) through /contextaction; that path isn't verified on FM27 here and showed the game's dialogs, so
// such entries are refused instead and left to the user.
internal sealed class StaffEditorBridgeClient(GameBridge bridge, GameDialogs dialogs) : IStaffEditorGameClient
{
    public async Task<StaffMember?> FindMemberAsync(int staffId, CancellationToken cancellationToken = default)
    {
        var members = await bridge.GetListAsync<BridgeStaffMemberDto>(
            BridgeQuery.FromHuman().List(StaffConstants.Members).WithHumanAndTeam()
                .Props([GameConstants.UniqueId, GameConstants.Name, StaffConstants.Job]),
            cancellationToken, gapsExpected: true);

        return members.Items.Select(item => item.Values).FirstOrDefault(member => member.Id == staffId)?.Adapt<StaffMember>();
    }

    public async Task<HashSet<StaffMenuAction>> GetOfferedActionsAsync(int? staffId, CancellationToken cancellationToken = default)
    {
        var offered = new HashSet<StaffMenuAction>();

        foreach (var record in Records(staffId))
        {
            var keys = await OfferedAsync(record, cancellationToken);
            offered.UnionWith(Enum.GetValues<StaffMenuAction>().Where(action => keys.Contains(ActionKey(StaffConstants.ActionIdOf(action)))));
        }

        return offered;
    }

    public async Task<List<MenuEntry>?> GetMenuAsync(int? staffId, StaffMenuAction action, CancellationToken cancellationToken = default)
    {
        return await MenuAsync(staffId, action, cancellationToken) is { } menu
            ? menu.Items.Adapt<List<MenuEntry>>()
            : null;
    }

    public async Task RunMenuEntryAsync(
        int? staffId, StaffMenuAction action, IReadOnlyList<int> entry, IReadOnlyList<string> labels, string? confirmation = null,
        CancellationToken cancellationToken = default)
    {
        if (entry.Count == 0 || labels.Count != entry.Count)
        {
            throw new ArgumentException("Name the menu entry to pick, with its label at each level.", nameof(entry));
        }

        if (await dialogs.OpenDialogAsync(cancellationToken) is { } open)
        {
            throw new GameRejectedException($"A dialog is open in the game ({open}): ask the user to answer it first. Nothing was sent.");
        }

        // Everything the send needs is built first, so the menu read below is the last thing before the send. The payload
        // is where the game keeps the entry's ActionData: on a top entry itself, on one below in its RowData.
        var payload = $"@{ScoutingConstants.MenuItems}[{Format(entry[0])}]"
                      + string.Concat(entry.Skip(1).Select(index => $".ChildList.{Format(index)}"))
                      + (entry.Count > 1 ? ".RowData.ActionData" : ".ActionData");
        var actionId = StaffConstants.ActionIdOf(action);
        var shown = string.Join(" > ", labels);

        if (await MenuAsync(staffId, action, cancellationToken) is not { } menu)
        {
            throw new GameRejectedException($"The game's menu no longer offers {action}. Nothing was sent; run the dry run again.");
        }

        // The menu is read again here, after the save check: the game may have changed it since the entry was picked.
        // The entry must still be at that place with those labels, greyed out at no level, and run EventFmxDoAction (44):
        // the plugin reads a missing event as 0, so any other would run as something else. A menu the game rebuilds in
        // the few milliseconds before the send isn't caught.
        var item = EntryAt(menu.Items, entry, labels)
                   ?? throw new GameRejectedException(
                       $"The game's menu for {action} changed since the check: it no longer has '{shown}' to pick. " +
                       "Nothing was sent; run the dry run again.");

        var eventId = Fields(item).Event;

        if (eventId != ScoutingConstants.DoActionEventId)
        {
            throw new GameRejectedException(
                $"The game's entry '{shown}' sends event {eventId?.ToString(CultureInfo.InvariantCulture) ?? "none"} (it opens " +
                "a panel or dialog), which this tool doesn't send. Nothing was sent; ask the user to pick it in the game.");
        }

        // The terms checked by the service (for a sacking, the ones the user agreed to) must still be the ones the entry
        // states now.
        var now = item.Adapt<MenuEntry>().Confirmation;

        if (confirmation is not null && !ConfirmationText.SameAs(now, confirmation))
        {
            throw new GameRejectedException(
                $"The game's confirmation for '{shown}' is now \"{now}\", not the one agreed to (\"{confirmation}\"). " +
                "Nothing was sent; show the user the new terms and run the dry run again.");
        }

        try
        {
            await bridge.WriteAsync<JsonElement>(
                OnAction(menu.Record, actionId).ToWrite("/native",
                    ("event", ScoutingConstants.DoActionEvent), ("field", $"Data:{payload}"), ("template", "none")),
                cancellationToken);
        }
        catch (GameUnavailableException exception)
        {
            // Sent, but not answered: the game may have taken it.
            throw new GameAnswerLostException($"The game's answer to the pick of '{shown}' was lost: {exception.Message}", exception);
        }
    }

    // The entry at that place when each level still has that label (case and outer spaces aside) and isn't greyed out,
    // and the entry can be picked: no sub-entries.
    private static BridgeMenuItemDto? EntryAt(List<BridgeMenuItemDto> items, IReadOnlyList<int> entry, IReadOnlyList<string> labels)
    {
        BridgeMenuItemDto? item = null;
        List<BridgeMenuItemDto>? level = items;

        for (var i = 0; i < entry.Count; i++)
        {
            if (level is null || entry[i] < 0 || entry[i] >= level.Count)
            {
                return null;
            }

            item = level[entry[i]];

            // The game greys an entry out in its RowData or beside it (an advert already placed, seen by the fork as
            // {"RowData":{...,"Disabled":false},"Disabled":true,"Hint":"A vaga já foi anunciada."}).
            if (item is null
                || !string.Equals(Label(item).Trim(), labels[i].Trim(), StringComparison.OrdinalIgnoreCase)
                || item.Disabled == true || item.RowData?.Disabled == true)
            {
                return null;
            }

            level = item.ChildList;
        }

        return item is null || item.ChildList is { Count: > 0 } ? null : item;
    }

    private static BridgeMenuItemDto Fields(BridgeMenuItemDto item)
    {
        return item.Text is null && item.RowData is not null ? item.RowData : item;
    }

    private static string Label(BridgeMenuItemDto item)
    {
        return (string.IsNullOrWhiteSpace(item.Text) ? item.RowData?.Text : item.Text) ?? string.Empty;
    }

    // The action's entries, from the first record that offers it. Entries the game didn't answer, failed to read or
    // left out are unknown, not an empty menu.
    private async Task<(string Record, List<BridgeMenuItemDto> Items)?> MenuAsync(int? staffId, StaffMenuAction action, CancellationToken cancellationToken)
    {
        var actionId = StaffConstants.ActionIdOf(action);

        foreach (var record in Records(staffId))
        {
            if (!(await OfferedAsync(record, cancellationToken)).Contains(ActionKey(actionId)))
            {
                continue;
            }

            var menu = await bridge.GetRecordAsync<BridgeMenuDto>(
                OnAction(record, actionId).Props([ScoutingConstants.MenuItems]), cancellationToken);

            if (menu.Pending?.Contains(ScoutingConstants.MenuItems) == true)
            {
                throw new GameUnavailableException("The game didn't answer the staff menu in time (it may be busy).");
            }

            if (menu.Errors?.TryGetValue(ScoutingConstants.MenuItems, out var error) == true)
            {
                throw new GameUnavailableException($"The game failed to read the staff menu: {error}");
            }

            return (record, menu.Values.Items ?? throw new GameUnavailableException("The game left out the staff menu's entries."));
        }

        return null;
    }

    private static IEnumerable<string> Records(int? staffId)
    {
        return staffId is { } id ? [StaffConstants.MemberRecord(id)] : StaffConstants.ClubRecords;
    }

    // The menu actions the game offers for the record now, keyed as the game lists them ("#<action id>").
    private async Task<HashSet<string>> OfferedAsync(string record, CancellationToken cancellationToken)
    {
        var offered = await bridge.GetRecordAsync<BridgeActionsDto>(
            BridgeQuery.FromGame()
                .RefList(ScoutingConstants.Records, GameConstants.HumanRoot, record)
                .WithHumanAndTeam()
                .Props([ScoutingConstants.Actions]),
            cancellationToken);

        // Actions the game didn't answer in time are unknown: read as none, a sent action would look taken away.
        if (offered.Pending?.Contains(ScoutingConstants.Actions) == true)
        {
            throw new GameUnavailableException("The game didn't answer which staff actions it offers (it may be busy).");
        }

        // A read the game failed is unknown too, not an empty menu.
        if (offered.Errors?.TryGetValue(ScoutingConstants.Actions, out var error) == true)
        {
            throw new GameUnavailableException($"The game failed to read which staff actions it offers: {error}");
        }

        return offered.Values.Actions?.Keys.ToHashSet() ?? [];
    }

    private static BridgeQuery OnAction(string record, uint actionId)
    {
        return BridgeQuery.FromGame()
            .Base(ScoutingConstants.Action)
            .Context(ScoutingConstants.ActionId, actionId)
            .RefList(ScoutingConstants.Records, GameConstants.HumanRoot, record)
            .WithHumanAndTeam();
    }

    private static string ActionKey(uint actionId)
    {
        return $"#{actionId.ToString(CultureInfo.InvariantCulture)}";
    }

    private static string Format(int value)
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }
}
