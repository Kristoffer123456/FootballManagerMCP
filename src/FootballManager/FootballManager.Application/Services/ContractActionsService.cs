using System.Globalization;
using System.Text;
using FluentResults;
using FootballManager.Application.Exceptions;
using FootballManager.Application.Interfaces;
using FootballManager.Application.ResultErrors;
using FootballManager.Domain.Contracts;
using FootballManager.Domain.Messages;
using FootballManager.Domain.Saves;
using FootballManager.Domain.Scouting;

namespace FootballManager.Application.Services;

// Contract changes go through the player's own menu: the game builds it for him and offers only what fits his contract
// now, each entry with the confirmation it would show (for a release, its cost). A dry run reads the menu and says what
// would be picked; apply clears the save, picks the entry as a click does and answers the game's Yes/No dialog.
public class ContractActionsService(
    IScoutingEditorGameClient editor, IContractsGameClient contracts, ISaveGuard saveGuard, IInboxGameClient inbox)
    : IContractActionsService
{
    private readonly record struct MenuLeaf(List<int> Path, List<string> Labels, MenuEntry Entry, bool IsDisabled);

    // The game shows a contract change in the squad's contracts a moment after it's taken.
    private const int StateChecks = 5;
    private static readonly TimeSpan StatePoll = TimeSpan.FromMilliseconds(400);

    public Task<Result<ContractChange>> ReleaseAsync(
        int? playerId, ReleaseKind? how, bool apply, bool confirmRelease, string? expectedConfirmation = null,
        CancellationToken cancellationToken = default)
    {
        if (playerId is not { } id)
        {
            return Task.FromResult(NoPlayer());
        }

        // Required: the enum's 0 is Free, the release the club pays for, so an omitted kind must not read as it.
        if (how is not { } kind || !Enum.IsDefined(kind))
        {
            return Task.FromResult(Result.Fail<ContractChange>(new ValidationError(nameof(how), ["Say how: Free, Mutual or EndOfContract."])));
        }

        if (apply && !confirmRelease)
        {
            return Task.FromResult(Result.Fail<ContractChange>(new ValidationError("confirmRelease",
                ["Letting a player go can't be undone: apply needs confirmRelease=true, once the user has agreed to the dry run's terms."])));
        }

        // The terms the user agreed to: the dry run's confirmation, sent back as it was shown.
        if (apply && string.IsNullOrWhiteSpace(expectedConfirmation))
        {
            return Task.FromResult(Result.Fail<ContractChange>(new ValidationError(nameof(expectedConfirmation),
                ["Applying a release needs expectedConfirmation: the dry run's confirmation (its cost), as the user agreed to it."])));
        }

        var action = kind switch
        {
            ReleaseKind.Mutual => PlayerMenuAction.MutualTermination,
            ReleaseKind.EndOfContract => PlayerMenuAction.SetForRelease,
            ReleaseKind.Free => PlayerMenuAction.ReleaseOnFreeTransfer,
            _ => throw new ArgumentOutOfRangeException(nameof(how), kind, null)
        };

        return ChangeAsync(id, action, null, apply ? expectedConfirmation : null, apply, cancellationToken);
    }

    public Task<Result<ContractChange>> SetSquadStatusAsync(int? playerId, string? status, bool apply, CancellationToken cancellationToken = default)
    {
        if (playerId is not { } id)
        {
            return Task.FromResult(NoPlayer());
        }

        if (string.IsNullOrWhiteSpace(status))
        {
            return Task.FromResult(Result.Fail<ContractChange>(new ValidationError(nameof(status),
                ["Name the squad status as the game's menu labels it, e.g. \"Fast spiller\"."])));
        }

        return ChangeAsync(id, PlayerMenuAction.SetPlayingTime, status, null, apply, cancellationToken);
    }

    public Task<Result<ContractChange>> HandRenewalToDofAsync(int? playerId, bool apply, CancellationToken cancellationToken = default)
    {
        if (playerId is not { } id)
        {
            return Task.FromResult(NoPlayer());
        }

        return ChangeAsync(id, PlayerMenuAction.DofContractRenewal, null, null, apply, cancellationToken);
    }

    // The entry: the one labelled `wanted` among the menu's statuses, or else the menu's first entry the game lets be
    // picked. `approved`: for a release, the confirmation the user agreed to in the dry run.
    private async Task<Result<ContractChange>> ChangeAsync(
        int playerId, PlayerMenuAction action, string? wanted, string? approved, bool apply, CancellationToken cancellationToken)
    {
        try
        {
            if ((await editor.FindPlayersAsync([playerId], cancellationToken)).GetValueOrDefault(playerId) is not { } player)
            {
                return Result.Fail<ContractChange>(new EntityDoesNotExistError());
            }

            if (!(await editor.GetOfferedActionsAsync(playerId, cancellationToken)).Contains(action)
                || await editor.GetMenuAsync(playerId, action, cancellationToken) is not { Count: > 0 } menu)
            {
                return Fail("game", $"The game doesn't offer {Describe(action)} for {player.Name} now (his menu lacks it: " +
                                    "he may not be one of the club's own players, or his contract doesn't allow it).");
            }

            var leaves = Leaves(menu, [], [], false).ToList();
            var picked = wanted is null
                ? leaves.Where(leaf => !leaf.IsDisabled).Select(leaf => (MenuLeaf?)leaf).FirstOrDefault()
                : Find(leaves, wanted);

            if (picked is not { IsDisabled: false } leaf)
            {
                var labels = string.Join(", ", leaves.Select(each => each.Entry.Label + Unpickable(each)));
                return Fail(wanted is null ? "game" : "status", wanted is null
                    ? $"The game's menu for {player.Name} has no entry it lets be picked now: {labels}."
                    : $"The game's menu offers {player.Name} none of '{wanted}' it lets be picked now. Its entries: {labels}.");
            }

            var entry = leaf.Entry;
            var current = await ContractOfAsync(playerId, cancellationToken);

            // A status he has already would make the read back look like the change took, even if the game never got it.
            if (action == PlayerMenuAction.SetPlayingTime && current?.AgreedPlayingTime is { } now && Plain(now) == Plain(entry.Label))
            {
                return Fail("status", $"{player.Name}'s contract already promises '{now}': there is nothing to change.");
            }

            // Without the status before, the read back of a pick the game didn't answer can't tell the change from a
            // status he already had: it isn't sent.
            if (apply && action == PlayerMenuAction.SetPlayingTime && current?.AgreedPlayingTime is null)
            {
                return Fail("status", $"The game didn't give {player.Name}'s current squad status (get_contracts), so the change " +
                                      "couldn't be told from it: nothing was sent. Read his contracts again and retry.");
            }
            // A release is sent only on the terms the user agreed to: the confirmation the menu shows now must be the one
            // approved. Without one, its dialog couldn't be told from another one, so it isn't sent at all.
            if (apply && IsRelease(action))
            {
                if (string.IsNullOrWhiteSpace(entry.Confirmation))
                {
                    return Fail("expectedConfirmation", $"The game's menu states no confirmation for {Describe(action)} of {player.Name}, " +
                                                        "so its dialog can't be told from another one: nothing was sent. Ask the user to do it in the game.");
                }

                if (!ConfirmationText.SameAs(entry.Confirmation, approved))
                {
                    return Fail("expectedConfirmation", $"The game's confirmation is now \"{entry.Confirmation}\", not the one agreed to " +
                                                        $"(\"{approved}\"): nothing was sent. Show the user the new terms and run the dry run again.");
                }
            }

            var change = new ContractChange
            {
                PlayerId = player.Id,
                PlayerName = player.Name,
                Action = action,
                Choice = string.Join(" > ", leaf.Labels),
                Confirmation = entry.Confirmation,
                ConfirmationIsWarning = entry.ConfirmationIsWarning,
                AgreedPlayingTime = current?.AgreedPlayingTime,
                Choices = action == PlayerMenuAction.SetPlayingTime ? leaves.Select(each => each.Entry.Label).ToList() : []
            };

            if (IsRelease(action))
            {
                await CheckBoardAsync(change, cancellationToken);
            }

            if (!apply)
            {
                change.Notes.Add(!string.IsNullOrWhiteSpace(entry.Confirmation)
                    ? IsRelease(action)
                        ? "Show the user the game's confirmation (its cost) first. To apply, send it back unchanged as expectedConfirmation: " +
                          "the release is sent only while the menu still shows it, as the game sends it once its own dialog is answered \"Yes\"."
                        : "Show the user the game's confirmation first: applying sends it as the game does once that is answered \"Yes\", so the user agreeing here is the answer."
                    : IsRelease(action)
                        ? "The game's menu states no confirmation (no cost) for it, so its dialog can't be told from another one: " +
                          "the tool can't apply it. Ask the user to do it in the game (get_contracts shows his wage and time left)."
                        : "The game's menu states no confirmation for it: applying picks the entry but doesn't answer its dialog " +
                          "(nothing to tell it from another one by); the user answers it in the game.");
                return Result.Ok(change);
            }

            var clearance = await saveGuard.PrepareWriteAsync(cancellationToken);

            if (clearance.IsFailed)
            {
                return Result.Fail<ContractChange>(clearance.Errors);
            }

            change.Notes.Add(SaveNote(clearance.Value));
            await ApplyAsync(change, leaf, approved ?? entry.Confirmation ?? string.Empty, current is not null, cancellationToken);
            return Result.Ok(change);
        }
        catch (GameUnavailableException exception)
        {
            return Result.Fail<ContractChange>(new GameUnavailableError(exception.Message));
        }
        catch (GameRejectedException exception)
        {
            return Fail("game", exception.Message);
        }
    }

    // Picks the entry, answers its dialog, and reads the change back. From the pick on, nothing fails the call: each step
    // says what it did, so that the caller doesn't send again what the game may have taken. A refusal before the pick
    // (the menu changed, a dialog already open) throws: nothing was sent.
    private async Task ApplyAsync(ContractChange change, MenuLeaf leaf, string confirmation, bool wasInSquad, CancellationToken cancellationToken)
    {
        try
        {
            // A release is sent only while the entry still states the terms the user approved.
            await editor.ClickMenuEntryAsync(change.PlayerId, change.Action, leaf.Path, leaf.Labels,
                IsRelease(change.Action) ? confirmation : null, cancellationToken);
            change.Menu = MenuWrite.Written;
        }
        catch (GameAnswerLostException exception)
        {
            change.Menu = MenuWrite.Unknown;
            change.Notes.Add($"The game didn't answer the pick ({exception.Message}): the read back decides whether it took.");
        }

        if (change.Menu == MenuWrite.Written)
        {
            // Only the dialog of this action is answered: the one that holds the confirmation (for a release, the one
            // agreed to in the dry run). Without one, the dialog is only read, never answered.
            var dialog = await editor.AnswerDialogAsync(confirmation, cancellationToken);
            change.Dialog = dialog.State;
            change.DialogText = dialog.Text;
        }

        await ReadBackAsync(change, leaf.Entry.Label, wasInSquad, cancellationToken);

        if (change.Menu == MenuWrite.Unknown && change.Confirmed == true)
        {
            change.Menu = MenuWrite.Written;
        }

        // A read back that shows otherwise outweighs the pick and its dialog: the game didn't take it as asked.
        // A hand-over to the director of football shows no dialog and is only told from its menu entry going: without
        // that, whether it took isn't known (Confirmed null), which mustn't read as applied.
        var readBackDecides = change.Action == PlayerMenuAction.DofContractRenewal;

        // The entry is sent as the game's screen sends it once its own dialog was answered "Yes", so the game shows no
        // dialog after it (recorded release by hand, test save 18/08/2028): none shown is the pick taken as sent.
        change.Applied = change.Confirmed == true || (!readBackDecides && change.Confirmed != false && change.Menu == MenuWrite.Written && change.Dialog switch
        {
            DialogState.Answered => true,
            DialogState.NotShown => true,
            _ => false
        })
            ? AppliedState.Yes
            : AppliedState.Partial;

        // No dialog is what a send shows now: a partial one without a dialog is left to the read back's own note.
        if (change.Applied == AppliedState.Partial && change.Dialog != DialogState.NotShown)
        {
            change.Notes.Add(change.Dialog switch
            {
                DialogState.NotAnswered when change.DialogText is not null && string.IsNullOrWhiteSpace(confirmation) =>
                    "The game's menu states no confirmation for it, so its dialog wasn't answered: " +
                    $"\"{change.DialogText}\". Ask the user to answer it in the game.",
                DialogState.NotAnswered when change.DialogText is not null =>
                    "The game showed a dialog that doesn't hold the confirmation agreed to, so it wasn't answered: " +
                    $"\"{change.DialogText}\". Ask the user to resolve it in the game.",
                DialogState.NotAnswered =>
                    "The game's dialog couldn't be read, so it wasn't answered. Ask the user to check the game for an open dialog.",
                DialogState.Unknown =>
                    "\"Yes\" was sent to the game's dialog but it didn't close, or the game didn't answer. Ask the user to check the game.",
                _ => "The game didn't answer the pick and the read back doesn't show the change. Check the game before sending it again."
            });
        }
    }

    private async Task DofReadBackAsync(ContractChange change, CancellationToken cancellationToken)
    {
        try
        {
            for (var check = 0; check < StateChecks; check++)
            {
                if (check > 0)
                {
                    await Task.Delay(StatePoll, cancellationToken);
                }

                change.Confirmed = !(await editor.GetOfferedActionsAsync(change.PlayerId, cancellationToken)).Contains(change.Action);

                if (change.Confirmed == true)
                {
                    return;
                }
            }

            // The game can take the hand-over and leave the entry in his menu until it acts on it: on the test save
            // (Kasanwirjo, 17/08/2028) the director of football reported on the talks in the inbox later that day. So an
            // entry still offered doesn't say the hand-over was refused.
            change.Confirmed = null;
            change.Notes.Add("His menu still offers handing his renewal to the director of football, which the game can do " +
                             "until it acts on the hand-over: whether it took isn't known yet. Don't send it again; the " +
                             "director of football reports on the talks in the inbox (get_inbox) once he starts them.");
        }
        catch (Exception exception) when (exception is GameUnavailableException or GameRejectedException)
        {
            change.Confirmed = null;
            change.Notes.Add($"The hand-over was sent but reading his menu back failed ({exception.Message}): check the game before sending it again.");
        }
    }

    // What the squad's contracts show once the game has taken the change, compared with what was asked: the status
    // picked, or him gone from the first team. Only a change from the state before counts: a status he already had is
    // refused in the plan, and a release of one the first team didn't list can't be told. A read back that fails leaves
    // it unconfirmed, never an error.
    private async Task ReadBackAsync(ContractChange change, string picked, bool wasInSquad, CancellationToken cancellationToken)
    {
        // The game takes the hand-over without showing the dialog its menu states, and drops the entry from his menu:
        // the entry gone, which was there right before the pick, is the read back (test save, 18/11/2026).
        if (change.Action == PlayerMenuAction.DofContractRenewal)
        {
            await DofReadBackAsync(change, cancellationToken);
            return;
        }

        if (change.Action is not (PlayerMenuAction.SetPlayingTime or PlayerMenuAction.ReleaseOnFreeTransfer))
        {
            change.Notes.Add(change.Action == PlayerMenuAction.MutualTermination
                ? "He answers the offer later: confirmed stays null. Check get_contracts or his inbox after continuing."
                : "The game doesn't show this change in his contract: confirmed stays null. Check his menu before sending it again.");
            return;
        }

        if (change.Action == PlayerMenuAction.ReleaseOnFreeTransfer && !wasInSquad)
        {
            change.Notes.Add("The first team's contracts didn't list him before the release, so the read back can't show it: " +
                             "confirmed stays null. Check his club in the game before sending it again.");
            return;
        }

        try
        {
            for (var check = 0; check < StateChecks; check++)
            {
                if (check > 0)
                {
                    await Task.Delay(StatePoll, cancellationToken);
                }

                var contract = await ContractOfAsync(change.PlayerId, cancellationToken);
                change.StillInSquad = contract is not null;
                change.AgreedPlayingTimeAfter = contract?.AgreedPlayingTime;
                change.Confirmed = change.Action == PlayerMenuAction.SetPlayingTime
                    ? change.AgreedPlayingTimeAfter is { } after ? Plain(after) == Plain(picked) : null
                    : !change.StillInSquad;

                if (change.Confirmed == true)
                {
                    return;
                }
            }

            // A release shows only once the game's next day takes him off the squad, and the board can still block it:
            // on the test save Boakye's release (17/08/2028) was blocked as he was too valuable, and he stayed, while
            // Remmem's (18/08/2028) went through overnight. So a release he's still listed after is unknown, not refused.
            if (change.Action == PlayerMenuAction.ReleaseOnFreeTransfer)
            {
                change.Confirmed = null;
            }
        }
        catch (Exception exception) when (exception is GameUnavailableException or GameRejectedException)
        {
            change.Confirmed = null;
            change.Notes.Add($"The change was sent but reading it back failed ({exception.Message}): check get_contracts before sending it again.");
            return;
        }

        change.Notes.Add(change.Action == PlayerMenuAction.SetPlayingTime
            ? change.Confirmed == false
                ? $"His contract shows '{change.AgreedPlayingTimeAfter}', not '{picked}': check get_contracts before sending it again."
                : "The game didn't read back his status: check get_contracts before sending it again."
            : "The release was sent; the game decides it at its next day's processing, so the first team still lists him " +
              "for now. The board can block letting a player it values go: then the inbox (get_inbox) says so, the next " +
              "dry run shows it as boardBlock, and he stays. Don't send it again; after continuing, check get_inbox and get_squad.");
    }

    // How the board's refusal reads in the inbox: "Styret i Brann har blokkert frigivelsen av Oskar Stensby. Han blir
    // vurdert som for verdifull ..." (Norwegian, test save 19/08/2028). The English wording is a guess, not yet seen.
    // The message names him but carries no reference to him, so it is told by its words and his full name.
    public static readonly string[] BoardBlockWords = ["blokkert frigivelsen", "blocked the release"];

    // How far back in the inbox a refusal is looked for: the newest messages, which is where a recent one is.
    public const int BoardBlockLookback = 100;

    // The board decides a release only once the game moves on, so a refusal is in the inbox by the next time the
    // release is planned, not right after it is sent. A failed read leaves it unknown and only adds a note.
    private async Task CheckBoardAsync(ContractChange change, CancellationToken cancellationToken)
    {
        try
        {
            var page = await inbox.GetInboxAsync(false, 0, BoardBlockLookback, false, cancellationToken);
            var refusal = page.Messages.FirstOrDefault(message => IsBoardBlock(message, change.PlayerName));

            if (refusal is null)
            {
                return;
            }

            change.BoardBlock = $"{refusal.Date}: {refusal.Body ?? refusal.Title}";
            change.Notes.Add($"The board has already blocked letting {change.PlayerName} go ({refusal.Date}): \"{refusal.Body ?? refusal.Title}\" " +
                             "A new release will likely be blocked too. Show the user this before asking to send it.");
        }
        catch (GameUnavailableException exception)
        {
            change.Notes.Add($"The inbox couldn't be read to look for the board blocking his release ({exception.Message}).");
        }
    }

    private static bool IsBoardBlock(InboxMessage message, string playerName)
    {
        var text = $"{message.Title}\n{message.Body}";
        return text.Contains(playerName, StringComparison.OrdinalIgnoreCase)
               && BoardBlockWords.Any(words => text.Contains(words, StringComparison.OrdinalIgnoreCase));
    }

    private async Task<SquadPlayerContract?> ContractOfAsync(int playerId, CancellationToken cancellationToken)
    {
        return (await contracts.GetContractsAsync(cancellationToken)).FirstOrDefault(contract => contract.PlayerId == playerId);
    }

    private static string Unpickable(MenuLeaf leaf)
    {
        return !leaf.IsDisabled ? string.Empty : leaf.Entry.CanRun || leaf.Entry.Disabled ? " (greyed out)" : " (can't be picked)";
    }

    // Every entry that does something rather than open a sub-menu, with its path (an index per level, from the top), its
    // label at each level, and whether it or a level above it is greyed out.
    private static IEnumerable<MenuLeaf> Leaves(List<MenuEntry> entries, List<int> above, List<string> labelsAbove, bool disabledAbove)
    {
        for (var i = 0; i < entries.Count; i++)
        {
            List<int> path = [.. above, i];
            List<string> labels = [.. labelsAbove, entries[i].Label];
            var disabled = disabledAbove || entries[i].Disabled;

            if (entries[i].Children.Count == 0)
            {
                // An entry that sends no event can't be picked either: the game doesn't offer every status. Andrey
                // Quintino raised from "Jogador de rotação" to "Jogador do elenco" could go to "Reserva de impacto" and
                // back, but "Jogador de rotação" and below came with Event 0 (test save, 18/11/2026).
                yield return new MenuLeaf(path, labels, entries[i], disabled || !entries[i].CanRun);
                continue;
            }

            foreach (var leaf in Leaves(entries[i].Children, path, labels, disabled))
            {
                yield return leaf;
            }
        }
    }

    // The entry labelled so, ignoring case and accents; else the only one whose label holds it.
    private static MenuLeaf? Find(List<MenuLeaf> leaves, string wanted)
    {
        var key = Plain(wanted);
        var exact = leaves.Where(leaf => Plain(leaf.Entry.Label) == key).ToList();

        if (exact.Count > 0)
        {
            return exact[0];
        }

        var partial = leaves.Where(leaf => Plain(leaf.Entry.Label).Contains(key, StringComparison.Ordinal)).ToList();
        return partial.Count == 1 ? partial[0] : null;
    }

    private static string Plain(string text)
    {
        var letters = text.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark);
        return new string(letters.ToArray());
    }

    private static bool IsRelease(PlayerMenuAction action)
    {
        return action is PlayerMenuAction.ReleaseOnFreeTransfer or PlayerMenuAction.MutualTermination or PlayerMenuAction.SetForRelease;
    }

    private static string Describe(PlayerMenuAction action)
    {
        return action switch
        {
            PlayerMenuAction.ReleaseOnFreeTransfer => "a release on a free transfer",
            PlayerMenuAction.MutualTermination => "ending the contract by mutual consent",
            PlayerMenuAction.SetForRelease => "marking him to leave when his contract ends",
            PlayerMenuAction.SetPlayingTime => "a change of squad status",
            PlayerMenuAction.DofContractRenewal => "handing his renewal to the director of football",
            _ => action.ToString()
        };
    }

    // Required: an omitted id would read as 0, a player that doesn't exist.
    private static Result<ContractChange> NoPlayer()
    {
        return Fail("playerId", "Say which player: his FM id, from get_squad or get_contracts.");
    }

    private static Result<ContractChange> Fail(string field, string message)
    {
        return Result.Fail<ContractChange>(new ValidationError(field, [message]));
    }

    private static string SaveNote(SaveClearance save)
    {
        return save.Backup is null
            ? $"Written to the test save '{save.SaveName}', without a copy."
            : $"Checked '{save.SaveName}' ({save.Club}, game date {save.GameDate:yyyy-MM-dd}, version {save.GameVersion}) " +
              $"and copied it to {save.Backup} before writing.";
    }
}
