using FluentResults;
using FootballManager.Application.Exceptions;
using FootballManager.Application.Interfaces;
using FootballManager.Application.ResultErrors;
using FootballManager.Domain.Saves;
using FootballManager.Domain.Scouting;
using FootballManager.Domain.Staff;
using Choice = (string Label, System.Collections.Generic.List<int> Path, System.Collections.Generic.List<string> Labels, FootballManager.Domain.Scouting.MenuEntry Entry);

namespace FootballManager.Application.Services;

// Staff changes go through the menus the game builds for them, as the staff screen's do (ported from the
// viniciuscffreitas fork): the game offers only what fits the person now (no course for someone on one, no sacking for
// the user's own manager), each entry with the confirmation it would show. Actions are told apart by the game's action
// ids, never by their labels, so this works in any display language; an entry is named by the labels the dry run read
// from the game itself. A dry run reads the menu and says what would be picked; nothing is written without apply, and a
// sacking or a mutual termination also needs confirmDestructive and the dry run's confirmation sent back unchanged.
public class StaffEditingService(IStaffEditorGameClient game, ISaveGuard saveGuard) : IStaffEditingService
{
    private const string Separator = " > ";

    // The game takes the change a frame or more after it's sent.
    private static readonly TimeSpan SettlePause = TimeSpan.FromMilliseconds(500);

    private static readonly HashSet<StaffMenuAction> OnTheClub =
    [
        StaffMenuAction.AdvertiseJob, StaffMenuAction.AdvertiseCoachingJob, StaffMenuAction.AdvertiseScoutingJob,
        StaffMenuAction.AdvertiseMedicalJob
    ];

    // Ending someone's contract can't be undone.
    public static readonly HashSet<StaffMenuAction> Destructive = [StaffMenuAction.Dismiss, StaffMenuAction.MutualTermination];

    public async Task<Result<StaffAction>> RunActionAsync(
        int? staffId, StaffMenuAction? requested, IReadOnlyList<string>? entry, bool apply, bool confirmDestructive = false,
        string? expectedConfirmation = null, CancellationToken cancellationToken = default)
    {
        // No default action: a request that leaves it out must not fall on the enum's first value (Dismiss).
        if (requested is not { } action || !Enum.IsDefined(action))
        {
            return Fail("action", "Name the action to run, e.g. CoachingCourse or AdvertiseCoachingJob.");
        }

        if (entry is not null && entry.Any(string.IsNullOrWhiteSpace))
        {
            return Fail("entry", "Each label in entry must be text, as the dry run's menu shows it.");
        }

        if (OnTheClub.Contains(action) && staffId is not null)
        {
            return Fail("staffId", $"{action} runs on the club, not on a staff member: leave staffId out.");
        }

        if (!OnTheClub.Contains(action) && staffId is null)
        {
            return Fail("staffId", $"{action} runs on a staff member: give his FM id from get_staff.");
        }

        var destructive = Destructive.Contains(action);

        if (apply && destructive && !confirmDestructive)
        {
            return Fail("confirmDestructive",
                $"{action} ends his contract and can't be undone: apply needs confirmDestructive=true, once the user has agreed to the dry run's terms.");
        }

        if (apply && destructive && string.IsNullOrWhiteSpace(expectedConfirmation))
        {
            return Fail("expectedConfirmation",
                $"Applying {action} needs expectedConfirmation: the dry run's confirmation (its cost), as the user agreed to it.");
        }

        try
        {
            var plan = new StaffAction { Action = action, StaffId = staffId };

            if (staffId is { } id)
            {
                if (await game.FindMemberAsync(id, cancellationToken) is not { } member)
                {
                    return Fail("staffId", $"{id} is not on the first team's staff (get_staff lists who is).");
                }

                plan.StaffName = member.Name;
            }

            var offered = await game.GetOfferedActionsAsync(staffId, cancellationToken);

            if (!offered.Contains(action) || await game.GetMenuAsync(staffId, action, cancellationToken) is not { Count: > 0 } menu)
            {
                var others = offered.Count == 0 ? "none of the staff actions" : string.Join(", ", offered.Order());
                return Fail("action", $"The game's menu for {plan.StaffName ?? "the club"} doesn't offer {action} now; it offers {others}.");
            }

            plan.Menu = menu;
            var choices = Leaves(menu, []).ToList();
            var picked = entry is { Count: > 0 } ? Find(choices, entry) : choices.Count == 1 ? choices[0] : null;

            if (entry is { Count: > 0 } && picked is null)
            {
                return Fail("entry", $"The menu has no entry '{string.Join(Separator, entry)}' to pick; it has: {Labels(choices)}.");
            }

            if (picked is null && apply)
            {
                return Fail("entry", choices.Count == 0
                    ? "The game's menu has no entry it lets be picked now (all greyed out)."
                    : $"The menu has several entries: name the one to pick, among {Labels(choices)}.");
            }

            if (picked is { } chosen)
            {
                plan.Choice = chosen.Label;
                plan.CanApply = chosen.Entry.CanRun;
                plan.Confirmation = chosen.Entry.Confirmation;
                plan.ConfirmationIsWarning = chosen.Entry.ConfirmationIsWarning;
            }

            if (!apply)
            {
                plan.Notes.Add(DryRunNote(plan, destructive));
                return Result.Ok(plan);
            }

            var leaf = picked!.Value;

            // Only an entry that runs the menu's own event is sent: one that opens a panel or a dialog in the game (a
            // contract offer opens the negotiation) isn't something the tool can finish, so the user does it there.
            if (!leaf.Entry.CanRun)
            {
                return Fail("entry", $"'{leaf.Label}' opens a panel or dialog in the game rather than running at once: the tool " +
                                     "can't apply it. Nothing was sent; ask the user to pick it in the game.");
            }

            // A sacking or a mutual termination is sent only on the terms the user agreed to: the confirmation the menu
            // shows now must be the one approved. Without one, nothing would tell these terms from others.
            if (destructive)
            {
                if (string.IsNullOrWhiteSpace(leaf.Entry.Confirmation))
                {
                    return Fail("expectedConfirmation", $"The game's menu states no confirmation (no cost) for {action}, so the terms " +
                                                        "can't be checked: nothing was sent. Ask the user to do it in the game.");
                }

                if (!ConfirmationText.SameAs(leaf.Entry.Confirmation, expectedConfirmation))
                {
                    return Fail("expectedConfirmation", $"The game's confirmation is now \"{leaf.Entry.Confirmation}\", not the one " +
                                                        $"agreed to (\"{expectedConfirmation}\"): nothing was sent. Show the user the new " +
                                                        "terms and run the dry run again.");
                }
            }

            var clearance = await saveGuard.PrepareWriteAsync(cancellationToken);

            if (clearance.IsFailed)
            {
                return Result.Fail<StaffAction>(clearance.Errors);
            }

            plan.Notes.Add(SaveNote(clearance.Value));

            try
            {
                // The client checks the entry (and its confirmation) again right before the send.
                await game.RunMenuEntryAsync(staffId, action, leaf.Path, leaf.Labels,
                    destructive ? expectedConfirmation : leaf.Entry.Confirmation, cancellationToken);
                plan.Applied = true;
            }
            catch (GameAnswerLostException exception)
            {
                plan.SendUnconfirmed = true;
                plan.Notes.Add($"Sent, but the game's answer was lost ({exception.Message}): it may have taken it. " +
                               "Never send it again before checking the game (get_staff, or a new dry run).");
            }

            await Task.Delay(SettlePause, cancellationToken);

            // The action is sent by now: a read back the game doesn't answer must not report the apply as failed.
            try
            {
                plan.StillOffered = (await game.GetOfferedActionsAsync(staffId, cancellationToken)).Contains(action);
            }
            catch (GameUnavailableException exception)
            {
                plan.Notes.Add($"Sent, but the menu couldn't be read back ({exception.Message}): check it with get_staff before sending it again.");
            }

            if (destructive && plan.StillOffered == true)
            {
                plan.Notes.Add("The menu still offers it: the game may only act on it at its next day's processing. " +
                               "Don't send it again; check get_staff after continuing.");
            }

            return Result.Ok(plan);
        }
        catch (GameUnavailableException exception)
        {
            return Result.Fail<StaffAction>(new GameUnavailableError(exception.Message));
        }
        catch (GameRejectedException exception)
        {
            return Fail("game", exception.Message);
        }
    }

    private static string DryRunNote(StaffAction plan, bool destructive)
    {
        if (plan.Choice is null)
        {
            return "The menu has several entries: show the user the menu and name the one to pick in entry.";
        }

        if (plan.CanApply == false)
        {
            return "This entry opens a panel or dialog in the game: the tool can't apply it. Ask the user to pick it in the game.";
        }

        if (destructive)
        {
            return string.IsNullOrWhiteSpace(plan.Confirmation)
                ? "The game's menu states no confirmation (no cost) for it, so the tool can't apply it: ask the user to do it in the game."
                : "This can't be undone. Show the user who, the entry and the game's confirmation (its cost), and apply only once " +
                  "the user has explicitly agreed: apply=true, confirmDestructive=true and expectedConfirmation set to the " +
                  "confirmation, unchanged.";
        }

        return "Show the user the entry and the game's confirmation (if any), and apply only once the user has explicitly agreed.";
    }

    // Every entry the game doesn't grey out that has no sub-entries, under submenus it doesn't grey out either (a
    // greyed-out submenu can't be opened in the game).
    private static IEnumerable<Choice> Leaves(List<MenuEntry> entries, List<string> above)
    {
        for (var i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            var labels = above.Append(entry.Label).ToList();

            if (entry.Disabled)
            {
                continue;
            }

            if (entry.Children.Count > 0)
            {
                foreach (var (label, path, levels, leaf) in Leaves(entry.Children, labels))
                {
                    yield return (label, path.Prepend(i).ToList(), levels, leaf);
                }
            }
            else
            {
                yield return (string.Join(Separator, labels), [i], labels, entry);
            }
        }
    }

    private static Choice? Find(List<Choice> choices, IReadOnlyList<string> entry)
    {
        var wanted = string.Join(Separator, entry.Select(label => label.Trim()));

        foreach (var choice in choices)
        {
            if (string.Equals(string.Join(Separator, choice.Labels.Select(label => label.Trim())), wanted, StringComparison.OrdinalIgnoreCase))
            {
                return choice;
            }
        }

        return null;
    }

    private static string Labels(IEnumerable<Choice> choices)
    {
        return string.Join("; ", choices.Select(choice => $"'{choice.Label}'"));
    }

    private static Result<StaffAction> Fail(string property, string message)
    {
        return Result.Fail<StaffAction>(new ValidationError(property, [message]));
    }

    private static string SaveNote(SaveClearance save)
    {
        return save.Backup is null
            ? $"Written to the test save '{save.SaveName}', without a copy."
            : $"Checked '{save.SaveName}' ({save.Club}, game date {save.GameDate:yyyy-MM-dd}, version {save.GameVersion}) " +
              $"and copied it to {save.Backup} before writing.";
    }
}
