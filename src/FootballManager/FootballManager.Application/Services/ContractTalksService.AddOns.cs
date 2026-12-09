using System.Globalization;
using FootballManager.Application.Exceptions;
using FootballManager.Domain.Contracts;

namespace FootballManager.Application.Services;

// Bonuses and clauses in the contract on the table: added from what the talks list ("Legg til bonus", "Legg til
// klausul"), removed, and changed (an amount, a condition such as "15 %"), as the talks' editors do. Every request is
// found first, in the contract or among what can be added as they stand, so one that can't be changes nothing at all.
// A bonus or clause is told from the others by its name and condition: its place in the game's list shifts as they
// come and go, so it's found again before each write.
public partial class ContractTalksService
{
    private enum AddOnAction
    {
        Change,
        Add,
        Remove
    }

    private sealed record AddOnKey(string Name, string? Condition);

    // What one request does: a bonus or clause to add (Offer, with a condition to set once it's in unless its label
    // carries one), or one in the contract (Key) to remove or change.
    private sealed record AddOnPlan(
        string Label,
        AddOnAction Action,
        string Requested,
        string? Before,
        ContractAddOnOffer? Offer,
        AddOnKey? Key,
        long? Amount,
        ContractAddOnCondition? Condition,
        string? ConditionOnceAdded,
        ContractTermLock? Lock);

    private static string? AddOnProblem(IEnumerable<ContractAddOnRequest> addOns)
    {
        foreach (var addOn in addOns)
        {
            if (string.IsNullOrWhiteSpace(addOn.Name))
            {
                return "Each bonus or clause needs its name, as get_contract_talks shows it.";
            }

            switch (ActionOf(addOn))
            {
                case null:
                    return $"'{addOn.Name}': the action is add, remove or change, not '{addOn.Action}'.";
                case AddOnAction.Remove when addOn.Amount is not null || !string.IsNullOrWhiteSpace(addOn.Condition) ||
                                             addOn.Lock is not null:
                    return $"'{addOn.Name}' is to be removed: give it no amount, condition or lock.";
                case AddOnAction.Change when addOn.Amount is null && string.IsNullOrWhiteSpace(addOn.Condition) && addOn.Lock is null:
                    return $"'{addOn.Name}': give the amount, condition or lock to change it to, or the action add or remove.";
            }
        }

        return null;
    }

    private static AddOnAction? ActionOf(ContractAddOnRequest addOn)
    {
        return (addOn.Action ?? "").Trim().ToLowerInvariant() switch
        {
            "" or "change" => AddOnAction.Change,
            "add" => AddOnAction.Add,
            "remove" => AddOnAction.Remove,
            _ => null
        };
    }

    // The requests as plans, or the first that can't be carried out and why.
    private async Task<(List<AddOnPlan> Plans, string? Problem)> PlanAddOnsAsync(
        int playerId, IReadOnlyList<ContractAddOnRequest> requests, CancellationToken cancellationToken)
    {
        var editors = await ReadAddOnsAsync(playerId, cancellationToken);
        var offers = requests.Any(request => ActionOf(request) == AddOnAction.Add)
            ? await game.ReadAddOnOffersAsync(playerId, cancellationToken)
            : [];
        var plans = new List<AddOnPlan>();

        foreach (var request in requests)
        {
            var action = ActionOf(request)!.Value;
            var (plan, problem) = action == AddOnAction.Add ? PlanAdd(request, offers) : PlanInContract(request, action, editors);

            if (plan is null)
            {
                return ([], problem);
            }

            plans.Add(plan);
        }

        return (plans, null);
    }

    // One the talks list, by its label; a group's entry also by the group and the condition ("Lønn etter antall
    // ligakamper" with "15 kamper").
    private static (AddOnPlan? Plan, string? Problem) PlanAdd(ContractAddOnRequest request, List<ContractAddOnOffer> offers)
    {
        var condition = Blank(request.Condition);
        var offer = offers.FirstOrDefault(candidate => Same(candidate.Label, request.Name));
        var labelled = false;

        if (offer is null && condition is not null)
        {
            offer = offers.FirstOrDefault(candidate => Same(candidate.Label, $"{request.Name}: {condition}"));
            labelled = offer is not null;
        }

        if (offer is null)
        {
            return (null, $"The talks offer no '{request.Name}' to add; they offer " +
                          $"{Listed(offers.Where(candidate => !candidate.Disabled).Select(candidate => candidate.Label))}.");
        }

        if (offer.Disabled)
        {
            return (null, $"'{offer.Label}' can't be added. The game says: {Sentence(offer.Hint ?? "it is greyed out")}");
        }

        var later = labelled ? null : condition;

        return (new AddOnPlan(offer.Label, AddOnAction.Add, Requested(AddOnAction.Add, later, request.Amount, request.Lock), null,
            offer, null, request.Amount, null, later, request.Lock), null);
    }

    // One in the contract, by its name, or by its name and condition where two share a name.
    private static (AddOnPlan? Plan, string? Problem) PlanInContract(
        ContractAddOnRequest request, AddOnAction action, List<ContractAddOnEditor> editors)
    {
        var matches = editors.Where(editor => Same(FullLabel(editor), request.Name)).ToList();

        if (matches.Count == 0)
        {
            matches = editors.Where(editor => Same(editor.Name, request.Name)).ToList();
        }

        if (matches.Count == 0)
        {
            return (null, $"The contract has no '{request.Name}'; it has " +
                          $"{Listed(editors.Where(editor => editor.Name.Length > 0).Select(editor => LabelOf(editor, editors)))}.");
        }

        if (matches.Count > 1)
        {
            return (null, $"The contract has '{request.Name}' {matches.Count} times: name the one meant with its condition, " +
                          $"{Listed(matches.Select(FullLabel))}.");
        }

        var editor = matches[0];
        var label = LabelOf(editor, editors);
        var key = new AddOnKey(editor.Name, editor.Condition);

        if (action == AddOnAction.Remove)
        {
            return editor.CanBeRemoved
                ? (new AddOnPlan(label, action, Requested(action, null, null, null), Describe(editor), null, key, null, null, null,
                    null), null)
                : (null, $"The game doesn't let '{label}' be removed.");
        }

        ContractAddOnCondition? option = null;

        if (Blank(request.Condition) is { } condition)
        {
            if (editor.Conditions.Count == 0)
            {
                return (null, $"'{label}' has no condition to set.");
            }

            if ((option = ConditionOf(editor, condition)) is null)
            {
                return (null, $"'{label}' can't have the condition '{condition}'; the game offers " +
                              $"{Listed(editor.Conditions.Select(offered => offered.Shown ?? Amount(offered.Value)))}.");
            }
        }

        if (request.Amount is not null && editor.Cash is null)
        {
            return (null, $"'{label}' has no amount{(editor.Condition is null ? "" : $" (it is {editor.Condition})")}.");
        }

        if (request.Lock is { } wanted && editor.Lock is { } padlock && LockProblem(label, padlock, wanted) is { } locked)
        {
            return (null, locked);
        }

        return (new AddOnPlan(label, action, Requested(action, option?.Shown, request.Amount, request.Lock), Describe(editor), null,
            key, request.Amount, option, null, request.Lock), null);
    }

    private async Task<ContractTermChange> ApplyAddOnAsync(int playerId, AddOnPlan plan, CancellationToken cancellationToken)
    {
        var change = new ContractTermChange { Term = plan.Label, Before = plan.Before, Requested = plan.Requested };

        return plan.Action switch
        {
            AddOnAction.Add => await AddAsync(playerId, plan, change, cancellationToken),
            AddOnAction.Remove => await RemoveAsync(playerId, plan.Key!, change, cancellationToken),
            _ => await ChangeAsync(playerId, plan, change, cancellationToken)
        };
    }

    // Added, it's the one in the list that wasn't there before; the game gives it an amount of its own, which an
    // amount asked for then replaces.
    private async Task<ContractTermChange> AddAsync(
        int playerId, AddOnPlan plan, ContractTermChange change, CancellationToken cancellationToken)
    {
        var before = await ReadAddOnsAsync(playerId, cancellationToken);
        await game.AddAddOnAsync(playerId, plan.Offer!, cancellationToken);

        if (NewIn(before, await ReadAddOnsAsync(playerId, cancellationToken)) is not { } added)
        {
            change.Note = "The game didn't add it.";
            return change;
        }

        var key = new AddOnKey(added.Name, added.Condition);
        var notes = new List<string>();
        var reached = true;

        if (plan.ConditionOnceAdded is { } condition)
        {
            if (ConditionOf(added, condition) is { } option)
            {
                (key, var set) = await SetConditionAsync(playerId, key, option, cancellationToken);
                reached &= set;
                AddIf(notes, !set, "Its condition didn't take.");
            }
            else
            {
                reached = false;
                notes.Add(added.Conditions.Count == 0
                    ? "It has no condition to set."
                    : $"It can't have the condition '{condition}' (the game offers " +
                      $"{Listed(added.Conditions.Select(offered => offered.Shown ?? Amount(offered.Value)))}): it was left at {added.Condition}.");
            }
        }

        if (plan.Amount is { } amount)
        {
            if (added.Cash is null)
            {
                reached = false;
                notes.Add("It has no amount.");
            }
            else
            {
                var cash = await SetAddOnCashAsync(playerId, plan.Label, key, amount, cancellationToken);
                reached &= cash.Reached;
                AddIf(notes, cash.Note is not null, cash.Note!);
            }
        }

        if (plan.Lock is { } wanted)
        {
            var locked = await LockAddOnAsync(playerId, plan.Label, key, wanted, cancellationToken);
            reached &= locked is null;
            AddIf(notes, locked is not null, locked!);
        }

        return await Settled(playerId, key, change, reached, notes, cancellationToken);
    }

    private async Task<ContractTermChange> RemoveAsync(
        int playerId, AddOnKey key, ContractTermChange change, CancellationToken cancellationToken)
    {
        var editors = await ReadAddOnsAsync(playerId, cancellationToken);

        if (FindAddOn(editors, key) is not { } editor)
        {
            change.Reached = true;
            change.Note = "It was no longer in the contract.";
            return change;
        }

        await game.RemoveAddOnAsync(playerId, editor, cancellationToken);

        var left = (await ReadAddOnsAsync(playerId, cancellationToken)).Count(candidate => Matches(candidate, key));
        change.Reached = left < editors.Count(candidate => Matches(candidate, key));
        change.After = change.Reached ? null : Describe(editor);
        change.Note = change.Reached ? null : "The game didn't remove it.";
        return change;
    }

    private async Task<ContractTermChange> ChangeAsync(
        int playerId, AddOnPlan plan, ContractTermChange change, CancellationToken cancellationToken)
    {
        var key = plan.Key!;

        if (FindAddOn(await ReadAddOnsAsync(playerId, cancellationToken), key) is null)
        {
            change.Note = "It was no longer in the contract: nothing was changed in it.";
            return change;
        }

        var notes = new List<string>();
        var reached = true;

        if (plan.Condition is { } option)
        {
            (key, var set) = await SetConditionAsync(playerId, key, option, cancellationToken);
            reached &= set;
            AddIf(notes, !set, "Its condition didn't take.");
        }

        if (plan.Amount is { } amount)
        {
            var cash = await SetAddOnCashAsync(playerId, plan.Label, key, amount, cancellationToken);
            reached &= cash.Reached;
            AddIf(notes, cash.Note is not null, cash.Note!);
        }

        if (plan.Lock is { } wanted)
        {
            var locked = await LockAddOnAsync(playerId, plan.Label, key, wanted, cancellationToken);
            reached &= locked is null;
            AddIf(notes, locked is not null, locked!);
        }

        return await Settled(playerId, key, change, reached, notes, cancellationToken);
    }

    // Its padlock set as asked; null when it took, else why not.
    private async Task<string?> LockAddOnAsync(
        int playerId, string label, AddOnKey key, ContractTermLock wanted, CancellationToken cancellationToken)
    {
        var editor = FindAddOn(await ReadAddOnsAsync(playerId, cancellationToken), key)
                     ?? throw new GameUnavailableException($"'{key.Name}' is no longer in the contract.");

        if (editor.Lock?.Current == wanted)
        {
            return null;
        }

        if (editor.Lock is { } padlock && LockProblem(label, padlock, wanted) is { } problem)
        {
            return problem;
        }

        await game.SetAddOnLockAsync(playerId, editor, wanted, cancellationToken);

        return FindAddOn(await ReadAddOnsAsync(playerId, cancellationToken), key)?.Lock?.Current == wanted
            ? null
            : "Its lock didn't take.";
    }

    // The bonus or clause as the game holds it at the end.
    private async Task<ContractTermChange> Settled(
        int playerId, AddOnKey key, ContractTermChange change, bool reached, List<string> notes, CancellationToken cancellationToken)
    {
        var now = FindAddOn(await ReadAddOnsAsync(playerId, cancellationToken), key);
        AddIf(notes, now is null, "It couldn't be found again in the contract: read the talks with get_contract_talks.");

        change.After = now is null ? null : Describe(now);
        change.Reached = reached && now is not null;
        change.Note = notes.Count == 0 ? null : string.Join(" ", notes);
        return change;
    }

    // Its condition set to one it offers; the key it's found by afterwards (the old one when it didn't take).
    private async Task<(AddOnKey Key, bool Set)> SetConditionAsync(
        int playerId, AddOnKey key, ContractAddOnCondition option, CancellationToken cancellationToken)
    {
        var editor = FindAddOn(await ReadAddOnsAsync(playerId, cancellationToken), key)
                     ?? throw new GameUnavailableException($"'{key.Name}' is no longer in the contract.");

        if (Same(editor.Condition, option.Shown))
        {
            return (key, true);
        }

        await game.SetAddOnConditionAsync(playerId, editor, option.Value, cancellationToken);

        var changed = key with { Condition = option.Shown };
        return FindAddOn(await ReadAddOnsAsync(playerId, cancellationToken), changed) is null ? (key, false) : (changed, true);
    }

    private Task<ContractTermChange> SetAddOnCashAsync(
        int playerId, string label, AddOnKey key, long amount, CancellationToken cancellationToken)
    {
        return SetCashAsync(playerId, label, token => ReadAddOnCashAsync(playerId, key, token), amount, cancellationToken);
    }

    private async Task<ContractCashTerm> ReadAddOnCashAsync(int playerId, AddOnKey key, CancellationToken cancellationToken)
    {
        var editor = FindAddOn(await ReadAddOnsAsync(playerId, cancellationToken), key)
                     ?? throw new GameUnavailableException($"'{key.Name}' is no longer in the contract.");
        return editor.Cash ?? throw new GameUnavailableException($"The game answered '{key.Name}' without its amount.");
    }

    private async Task<List<ContractAddOnEditor>> ReadAddOnsAsync(int playerId, CancellationToken cancellationToken)
    {
        return await game.ReadAddOnsAsync(playerId, cancellationToken)
               ?? throw new GameUnavailableException("The player is no longer in any list the tools read.");
    }

    // The first in the list after that the list before doesn't account for.
    private static ContractAddOnEditor? NewIn(List<ContractAddOnEditor> before, List<ContractAddOnEditor> after)
    {
        var known = before.Select(editor => new AddOnKey(editor.Name, editor.Condition)).ToList();

        foreach (var editor in after)
        {
            var place = known.FindIndex(key => Matches(editor, key));

            if (place < 0)
            {
                return editor;
            }

            known.RemoveAt(place);
        }

        return null;
    }

    private static ContractAddOnEditor? FindAddOn(IEnumerable<ContractAddOnEditor> editors, AddOnKey key)
    {
        return editors.FirstOrDefault(editor => Matches(editor, key));
    }

    private static bool Matches(ContractAddOnEditor editor, AddOnKey key)
    {
        return Same(editor.Name, key.Name) && (key.Condition is null ? editor.Condition is null : Same(editor.Condition, key.Condition));
    }

    // A condition it offers, as the game shows it ("15 %") or by its number ("15").
    private static ContractAddOnCondition? ConditionOf(ContractAddOnEditor editor, string given)
    {
        var shown = editor.Conditions.FirstOrDefault(option => Same(option.Shown, given));

        if (shown is not null)
        {
            return shown;
        }

        return long.TryParse(given.Trim().TrimEnd('%').Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)
            ? editor.Conditions.FirstOrDefault(option => option.Value == number)
            : null;
    }

    private static string FullLabel(ContractAddOnEditor editor)
    {
        return editor.Condition is null ? editor.Name : $"{editor.Name}: {editor.Condition}";
    }

    // Its name, with its condition where another in the contract has the same name.
    private static string LabelOf(ContractAddOnEditor editor, List<ContractAddOnEditor> editors)
    {
        return editors.Count(other => Same(other.Name, editor.Name)) > 1 ? FullLabel(editor) : editor.Name;
    }

    private static string? Describe(ContractAddOnEditor editor)
    {
        var locked = editor.Lock?.Current is { } current and not ContractTermLock.Negotiable ? current.ToString() : null;
        var parts = new[] { editor.Condition, editor.Cash?.Shown, locked }.Where(part => !string.IsNullOrWhiteSpace(part)).ToList();
        return parts.Count == 0 ? null : string.Join(", ", parts);
    }

    private static string Requested(AddOnAction action, string? condition, long? amount, ContractTermLock? padlock)
    {
        var parts = new[]
        {
            action switch { AddOnAction.Add => "add", AddOnAction.Remove => "remove", _ => null },
            condition,
            amount is { } given ? Amount(given) : null,
            padlock?.ToString()
        };

        return string.Join(", ", parts.Where(part => part is not null));
    }

    private static string Amount(long amount)
    {
        return amount.ToString(CultureInfo.InvariantCulture);
    }

    private static string Listed(IEnumerable<string> labels)
    {
        var quoted = labels.Select(label => $"'{label}'").ToList();
        return quoted.Count == 0 ? "none" : string.Join(", ", quoted);
    }

    private static string? Blank(string? text)
    {
        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }

    // The game's own text, ended as a sentence before what follows it.
    private static string Sentence(string text)
    {
        var trimmed = text.Trim();
        return trimmed.Length > 0 && ".!?".Contains(trimmed[^1]) ? trimmed : trimmed + ".";
    }

    private static void AddIf(List<string> notes, bool condition, string note)
    {
        if (condition)
        {
            notes.Add(note);
        }
    }
}
