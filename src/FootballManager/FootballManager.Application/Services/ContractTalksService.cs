using FluentResults;
using FootballManager.Application.Exceptions;
using FootballManager.Application.Interfaces;
using FootballManager.Application.ResultErrors;
using FootballManager.Domain.Contracts;
using FootballManager.Domain.Scouting;

namespace FootballManager.Application.Services;

public interface IContractTalksService
{
    /// <summary>
    /// A player's contract talks with the user's club, read live without opening them: where they stand, the promises
    /// he wants, the contract terms, what his agent says and the buttons the agent gives. Read only.
    /// </summary>
    Task<Result<ContractTalks>> GetAsync(int playerId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Presses one of the agent's buttons in the stage the talks are at, by its label: the talks are opened in the
    /// game (which starts them where none are under way), the button pressed and the panel closed again. A button of
    /// the contract stage sends the contract on the table, so it's pressed only when expectedWage and expectedLength
    /// match those terms. A button that ends the talks opens the game's confirmation dialog, answered "Yes" only when
    /// expectedConfirmation is its text. A dry run unless <paramref name="apply"/>; writes go through the save guard.
    /// </summary>
    Task<Result<ContractTalksPress>> PressAsync(
        int playerId, string button, bool apply, string? expectedWage = null, string? expectedLength = null,
        string? expectedConfirmation = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Changes the contract on the table in talks under way at the contract stage: its wage, length, loyalty bonus and
    /// agent fee, and its bonuses and clauses (added, removed, their amounts and conditions changed), as the talks'
    /// editors in the game do, without opening them. Nothing is sent to his agent. Amounts go the game's own steps (its
    /// + and - buttons), so one between them ends at the nearest, and the change says so. A dry run unless
    /// <paramref name="apply"/>; writes go through the save guard.
    /// </summary>
    Task<Result<ContractTermsChange>> SetTermsAsync(
        int playerId, ContractTermsRequest request, bool apply, CancellationToken cancellationToken = default);
}

// The game keeps a player's talks on his own record, in two parts: the promises he wants agreed before the contract,
// and the contract. Both answer whether talks are under way or not (then they hold what his agent would open with), so
// the stage is read from what they hold, and a manager's line in the agent's talk is what shows talks under way.
public partial class ContractTalksService(IContractTalksGameClient game, ISaveGuard saveGuard) : IContractTalksService
{
    public async Task<Result<ContractTalksPress>> PressAsync(
        int playerId, string button, bool apply, string? expectedWage = null, string? expectedLength = null,
        string? expectedConfirmation = null, CancellationToken cancellationToken = default)
    {
        var read = await GetAsync(playerId, cancellationToken);

        if (read.IsFailed)
        {
            return Result.Fail<ContractTalksPress>(read.Errors);
        }

        var talks = read.Value;
        var agent = AgentAt(talks);
        var shown = agent?.Actions ?? [];
        var action = shown.FirstOrDefault(candidate => Same(candidate.Title, button));

        if (action is null)
        {
            return Refuse($"{talks.Name}'s agent shows no button '{button}' at the {talks.Stage} stage now; he shows: " +
                          $"{(shown.Count == 0 ? "none" : string.Join(", ", shown.Select(Described)))}. Nothing was pressed.");
        }

        if (!action.Enabled)
        {
            return Refuse($"'{action.Title}' is greyed out in the game now: pressing it does nothing. Nothing was pressed.");
        }

        if (action.EndsTalks && string.IsNullOrWhiteSpace(action.Confirmation))
        {
            return Refuse($"'{action.Title}' ends the talks, and the game gives no confirmation text to check its dialog " +
                          "against: ask the user to end them in the game. Nothing was pressed.");
        }

        if (action.EndsTalks && apply && !Same(action.Confirmation, expectedConfirmation))
        {
            return Refuse($"'{action.Title}' ends the talks, which can't be undone: the game asks \"{action.Confirmation}\". " +
                          "Once the user has agreed, give that text as expectedConfirmation. Nothing was pressed.");
        }

        if (talks.Stage == ContractTalksStage.Contract
            && (!Same(talks.Terms?.Wage, expectedWage) || !Same(talks.Terms?.Length, expectedLength)))
        {
            return Refuse($"'{action.Title}' sends the contract on the table to his agent: give expectedWage and " +
                          "expectedLength as get_contract_talks shows the terms the user agreed to. They are now: wage " +
                          $"'{talks.Terms?.Wage}', length '{talks.Terms?.Length}'. Nothing was pressed.");
        }

        var press = new ContractTalksPress
        {
            PlayerId = playerId, Name = talks.Name, Button = action.Title, Stage = talks.Stage, Talks = talks,
            Confirmation = action.Confirmation
        };

        if (!apply)
        {
            press.Notes.Add($"Dry run: nothing was pressed. With apply=true the tool opens his talks in the game, presses " +
                            $"'{action.Title}' and closes them again; the talks stay where the press leaves them.");

            if (action.EndsTalks)
            {
                press.Notes.Add($"'{action.Title}' ends the talks, which can't be undone, and the game asks to confirm: " +
                                $"\"{action.Confirmation}\". The tool answers Yes only with that text as expectedConfirmation, " +
                                "given once the user has agreed.");
            }

            if (!UnderWay(talks))
            {
                press.Notes.Add("No talks are under way: opening them starts them, as his menu's contract entry does.");
            }

            return Result.Ok(press);
        }

        try
        {
            var clearance = await saveGuard.PrepareWriteAsync(cancellationToken);

            if (clearance.IsFailed)
            {
                return Result.Fail<ContractTalksPress>(clearance.Errors);
            }

            press.Notes.Add(clearance.Value.Backup is null
                ? $"Written to the test save '{clearance.Value.SaveName}', without a copy."
                : $"Copied '{clearance.Value.SaveName}' to {clearance.Value.Backup} before writing.");

            try
            {
                if (!await game.OpenAsync(playerId, cancellationToken))
                {
                    return Result.Fail<ContractTalksPress>(new GameUnavailableError(
                        "His talks didn't show in the game with the agent's buttons: nothing was pressed."));
                }

                // What the open talks hold is what the button sends.
                if (talks.Stage == ContractTalksStage.Contract)
                {
                    var opened = await GetAsync(playerId, cancellationToken);

                    if (opened.IsFailed || !Same(opened.Value.Terms?.Wage, expectedWage)
                                        || !Same(opened.Value.Terms?.Length, expectedLength))
                    {
                        return Refuse("The open talks hold other terms than those agreed to " +
                                      (opened.IsFailed ? "(they couldn't be read)" : $"(wage '{opened.Value.Terms?.Wage}', " +
                                                                                    $"length '{opened.Value.Terms?.Length}')") +
                                      ": nothing was pressed.");
                    }
                }

                if (!await game.PressAsync(action.Title, cancellationToken))
                {
                    return Refuse($"The open talks showed no button '{action.Title}' of the agent's (the panel may show " +
                                  "another stage than his record): nothing was pressed.");
                }

                press.Applied = true;

                if (action.EndsTalks)
                {
                    var answer = await game.ConfirmAsync(action.Confirmation!, cancellationToken);
                    press.Notes.Add(answer.State switch
                    {
                        DialogState.Answered => "The game's confirmation was answered Yes.",
                        DialogState.NotShown => "No confirmation showed in the game: read the talks to see whether they ended.",
                        DialogState.NotAnswered => $"The dialog that showed (\"{answer.Text}\") isn't the one asked for, so it " +
                                                   "wasn't answered: the talks go on. The user answers it in the game.",
                        _ => "The confirmation was answered Yes, but whether it closed isn't known: read the talks."
                    });
                }
            }
            finally
            {
                await game.CloseAsync(CancellationToken.None);
            }

            var after = await GetAsync(playerId, cancellationToken);

            if (after.IsFailed)
            {
                press.Notes.Add("Pressed, but the talks couldn't be read back: read them with get_contract_talks.");
                return Result.Ok(press);
            }

            press.AgentReply = NewLines(talks.PromisesAgent, after.Value.PromisesAgent)
                .Concat(NewLines(talks.ContractAgent, after.Value.ContractAgent))
                .ToList();
            press.Talks = after.Value;
            press.Notes.Add("The talks panel was closed again; the talks stay where the press left them.");
            return Result.Ok(press);
        }
        catch (GameUnavailableException exception)
        {
            return Result.Fail<ContractTalksPress>(new GameUnavailableError(exception.Message));
        }
        catch (GameRejectedException exception)
        {
            return Refuse($"The game refused: {exception.Message}");
        }
    }

    // The game's steps grow with the amount, so from its nearest preset a target is a few dozen steps away at most.
    private const int MaxSteps = 300;

    public async Task<Result<ContractTermsChange>> SetTermsAsync(
        int playerId, ContractTermsRequest request, bool apply, CancellationToken cancellationToken = default)
    {
        var amounts = AmountsOf(request).ToList();
        var addOns = request.AddOns ?? [];
        var locks = request.Locks ?? [];

        if (amounts.Count == 0 && string.IsNullOrWhiteSpace(request.Length) && addOns.Count == 0 && locks.Count == 0)
        {
            return RefuseTerms("Give at least one term to change: wage, length, loyaltyBonus, agentFee, a lock on one of " +
                               "them, or a bonus or clause (addOns). Nothing was changed.");
        }

        if (amounts.Any(amount => amount.Target < 0) || addOns.Any(addOn => addOn.Amount < 0))
        {
            return RefuseTerms("An amount can't be below zero. Nothing was changed.");
        }

        if (AddOnProblem(addOns) is { } shape)
        {
            return RefuseTerms($"{shape} Nothing was changed.");
        }

        var read = await GetAsync(playerId, cancellationToken);

        if (read.IsFailed)
        {
            return Result.Fail<ContractTermsChange>(read.Errors);
        }

        var talks = read.Value;

        if (talks.Stage != ContractTalksStage.Contract)
        {
            return RefuseTerms($"{talks.Name}'s talks are at the {talks.Stage} stage: the contract can be changed once they " +
                               "have moved on to it (the promises agreed). Nothing was changed.");
        }

        if (!UnderWay(talks))
        {
            return RefuseTerms($"No talks with {talks.Name} are under way: the contract shown is what his agent would open " +
                               "with. Nothing was changed.");
        }

        string? length = null;

        if (!string.IsNullOrWhiteSpace(request.Length) && (length = LengthOf(talks.Terms, request.Length)) is null)
        {
            var offered = talks.Terms?.LengthOptions ?? [];
            return RefuseTerms($"The talks offer no length '{request.Length}'; they offer " +
                               $"{(offered.Count == 0 ? "none" : string.Join(", ", offered.Select(option => $"'{option}'")))}. " +
                               "Nothing was changed.");
        }

        List<LockPlan> lockPlans = [];

        try
        {
            foreach (var (term, wanted) in locks.OrderBy(item => item.Key))
            {
                var padlock = await game.ReadLockAsync(playerId, term, cancellationToken)
                              ?? throw new GameUnavailableException("The player is no longer in any list the tools read.");

                if (LockProblem(LockName(term), padlock, wanted) is { } problem)
                {
                    return RefuseTerms($"{problem} Nothing was changed.");
                }

                lockPlans.Add(new LockPlan(term, wanted, padlock.Current));
            }
        }
        catch (GameUnavailableException exception)
        {
            return Result.Fail<ContractTermsChange>(new GameUnavailableError(exception.Message));
        }

        List<AddOnPlan> plans = [];

        if (addOns.Count > 0)
        {
            try
            {
                var (planned, problem) = await PlanAddOnsAsync(playerId, addOns, cancellationToken);

                if (problem is not null)
                {
                    return RefuseTerms($"{problem} Nothing was changed.");
                }

                plans = planned;
            }
            catch (GameUnavailableException exception)
            {
                return Result.Fail<ContractTermsChange>(new GameUnavailableError(exception.Message));
            }
        }

        var change = new ContractTermsChange { PlayerId = playerId, Name = talks.Name, Talks = talks };

        if (!apply)
        {
            if (length is not null)
            {
                change.Changes.Add(new ContractTermChange { Term = LengthTerm, Before = talks.Terms?.Length, Requested = length });
            }

            change.Changes.AddRange(amounts.Select(amount => new ContractTermChange
            {
                Term = TermName(amount.Kind), Before = ShownOf(talks.Terms, amount.Kind), Requested = AmountText(amount.Target)
            }));
            change.Changes.AddRange(lockPlans.Select(plan => new ContractTermChange
            {
                Term = LockName(plan.Term), Before = plan.Before?.ToString(), Requested = plan.Lock.ToString()
            }));
            change.Changes.AddRange(plans.Select(plan => new ContractTermChange
            {
                Term = plan.Label, Before = plan.Before, Requested = plan.Requested
            }));
            change.Notes.Add("Dry run: nothing was changed. With apply=true the tool changes the terms in the game without " +
                             "opening the talks, bonuses and clauses as the talks' editors add, remove and change them. " +
                             "Amounts go the game's own steps, as its + and - buttons do, so one between them ends at the " +
                             "nearest; a bonus or clause added starts at the game's own amount unless one is given. A lock " +
                             "is the padlock beside a term, telling his agent how firmly the club holds it once the contract " +
                             "is sent. Nothing is sent to his agent.");
            return Result.Ok(change);
        }

        try
        {
            var clearance = await saveGuard.PrepareWriteAsync(cancellationToken);

            if (clearance.IsFailed)
            {
                return Result.Fail<ContractTermsChange>(clearance.Errors);
            }

            change.Notes.Add(clearance.Value.Backup is null
                ? $"Written to the test save '{clearance.Value.SaveName}', without a copy."
                : $"Copied '{clearance.Value.SaveName}' to {clearance.Value.Backup} before writing.");

            if (length is not null)
            {
                change.Changes.Add(await SetLengthAsync(playerId, talks, length, cancellationToken));
            }

            foreach (var (kind, target) in amounts)
            {
                change.Changes.Add(await SetCashAsync(
                    playerId, TermName(kind), token => ReadCashAsync(playerId, kind, token), target, cancellationToken));
            }

            foreach (var plan in lockPlans)
            {
                change.Changes.Add(await LockAsync(playerId, plan, cancellationToken));
            }

            foreach (var plan in plans)
            {
                change.Changes.Add(await ApplyAddOnAsync(playerId, plan, cancellationToken));
            }

            change.Applied = true;
        }
        catch (GameUnavailableException exception)
        {
            return Result.Fail<ContractTermsChange>(new GameUnavailableError(exception.Message + Partly(change)));
        }
        catch (GameRejectedException exception)
        {
            return RefuseTerms($"The game refused: {exception.Message}{Partly(change)}");
        }

        var after = await GetAsync(playerId, cancellationToken);

        if (after.IsFailed)
        {
            change.Notes.Add("Changed, but the talks couldn't be read back: read them with get_contract_talks.");
        }
        else
        {
            change.Talks = after.Value;

            foreach (var lengthChange in change.Changes.Where(item => item is { Term: LengthTerm, Note: null }))
            {
                lengthChange.After = after.Value.Terms?.Length;
                lengthChange.Reached = Same(lengthChange.After, lengthChange.Requested);
            }
        }

        change.Notes.Add("Nothing was sent to his agent. press_contract_talks_button sends the contract on the table once " +
                         "the user agrees to it, with its wage and length as expectedWage and expectedLength.");
        return Result.Ok(change);
    }

    private const string LengthTerm = "length";

    private static IEnumerable<(ContractCashTermKind Kind, long Target)> AmountsOf(ContractTermsRequest request)
    {
        if (request.Wage is { } wage)
        {
            yield return (ContractCashTermKind.Wage, wage);
        }

        if (request.LoyaltyBonus is { } loyaltyBonus)
        {
            yield return (ContractCashTermKind.LoyaltyBonus, loyaltyBonus);
        }

        if (request.AgentFee is { } agentFee)
        {
            yield return (ContractCashTermKind.AgentFee, agentFee);
        }
    }

    // One of the lengths the talks offer, given whole or by its start ("3 år" for "3 år (Sep 2028 - Des 2031)").
    private static string? LengthOf(ContractTerms? terms, string given)
    {
        return (terms?.LengthOptions ?? []).FirstOrDefault(option =>
            Same(option, given) || Spaced(option).StartsWith(Spaced(given) + " (", StringComparison.CurrentCultureIgnoreCase));
    }

    private async Task<ContractTermChange> SetLengthAsync(int playerId, ContractTalks talks, string length, CancellationToken cancellationToken)
    {
        var change = new ContractTermChange { Term = LengthTerm, Before = talks.Terms?.Length, Requested = length };

        if (Same(talks.Terms?.Length, length))
        {
            change.After = talks.Terms?.Length;
            change.Reached = true;
        }
        else if (!await game.SetLengthAsync(playerId, length, cancellationToken))
        {
            change.After = talks.Terms?.Length;
            change.Note = "The talks no longer offered that length: it was left as it was.";
        }

        return change;
    }

    // A money term, a bonus's or clause's amount among them, read afresh by read after each write.
    private async Task<ContractTermChange> SetCashAsync(
        int playerId, string termName, Func<CancellationToken, Task<ContractCashTerm>> read, long target,
        CancellationToken cancellationToken)
    {
        var term = await read(cancellationToken);
        var change = new ContractTermChange { Term = termName, Before = term.Shown, Requested = AmountText(target) };

        if (!term.Editable)
        {
            change.Note = "The game doesn't let it be changed now: it was left as it was.";
        }
        else if (term.Amount != target)
        {
            term = await NearPresetAsync(playerId, term, target, read, cancellationToken);
            term = await StepTowardsAsync(playerId, term, target, read, cancellationToken);

            // The steps leave a preset's amount behind once they start, so one may still be nearer than where they end.
            if (term.Amount != target && term.Amount > 0)
            {
                term = await NearPresetAsync(playerId, term, target, read, cancellationToken);
            }
        }

        change.After = term.Shown;
        change.Reached = term.Amount == target;

        if (!change.Reached && change.Note is null)
        {
            change.Note = term.Amount < target && !term.CanRaise ? $"{term.Shown} is as high as the game lets it go."
                : term.Amount > target && !term.CanLower ? $"{term.Shown} is as low as the game lets it go."
                : $"The game's steps don't land on {AmountText(target)}: {term.Shown} is the nearest.";
        }

        if (!string.IsNullOrWhiteSpace(term.Warning))
        {
            change.Note = $"{change.Note} The game says: {term.Warning}".Trim();
        }

        return change;
    }

    private async Task<ContractCashTerm> ReadCashAsync(int playerId, ContractCashTermKind kind, CancellationToken cancellationToken)
    {
        return await game.ReadCashTermAsync(playerId, kind, cancellationToken)
               ?? throw new GameUnavailableException($"The game didn't answer the contract's {TermName(kind)}.");
    }

    // The game's preset nearest the target, when it is nearer than where the term stands. A preset is taken at the
    // amount it shows; one that doesn't show it written out is reckoned from the game's own unit at the rate the term
    // itself shows (which needs it above zero).
    private async Task<ContractCashTerm> NearPresetAsync(
        int playerId, ContractCashTerm term, long target, Func<CancellationToken, Task<ContractCashTerm>> read,
        CancellationToken cancellationToken)
    {
        if (term.Value <= 0 || term.Amount <= 0)
        {
            var lowest = term.Presets.Where(preset => preset.Value > 0).MinBy(preset => preset.Value);

            if (lowest is null || target <= 0)
            {
                return term;
            }

            await game.SelectCashPresetAsync(playerId, term, lowest.Value, cancellationToken);
            term = await read(cancellationToken);

            if (term.Value <= 0 || term.Amount <= 0)
            {
                return term;
            }
        }

        var rate = (double)term.Amount / term.Value;
        double AmountOf(ContractCashPreset preset) => preset.Amount ?? preset.Value * rate;
        var nearest = term.Presets.MinBy(preset => Math.Abs(AmountOf(preset) - target));

        if (nearest is null || nearest.Value == term.Value
                            || Math.Abs(AmountOf(nearest) - target) >= Math.Abs(term.Amount - target))
        {
            return term;
        }

        await game.SelectCashPresetAsync(playerId, term, nearest.Value, cancellationToken);
        return await read(cancellationToken);
    }

    // As the + and - buttons go, one step at a time; past the target, back to the nearer of the two. A step back lands
    // on the game's steps, so from an amount off them (one the game gave a bonus as it was added) it can go further back
    // than where it came from: then it goes forward again.
    private async Task<ContractCashTerm> StepTowardsAsync(
        int playerId, ContractCashTerm term, long target, Func<CancellationToken, Task<ContractCashTerm>> read,
        CancellationToken cancellationToken)
    {
        for (var step = 0; step < MaxSteps && term.Amount != target; step++)
        {
            var raise = target > term.Amount;

            if (raise ? !term.CanRaise : !term.CanLower)
            {
                break;
            }

            await game.StepCashTermAsync(playerId, term, raise, cancellationToken);
            var next = await read(cancellationToken);

            if (next.Amount == term.Amount)
            {
                return next;
            }

            if (raise ? next.Amount > target : next.Amount < target)
            {
                if (Math.Abs(term.Amount - target) >= Math.Abs(next.Amount - target))
                {
                    return next;
                }

                await game.StepCashTermAsync(playerId, next, !raise, cancellationToken);
                var back = await read(cancellationToken);

                if (Math.Abs(back.Amount - target) <= Math.Abs(next.Amount - target))
                {
                    return back;
                }

                await game.StepCashTermAsync(playerId, back, raise, cancellationToken);
                return await read(cancellationToken);
            }

            term = next;
        }

        return term;
    }

    private sealed record LockPlan(ContractMainTerm Term, ContractTermLock Lock, ContractTermLock? Before);

    private async Task<ContractTermChange> LockAsync(int playerId, LockPlan plan, CancellationToken cancellationToken)
    {
        var change = new ContractTermChange
        {
            Term = LockName(plan.Term), Before = plan.Before?.ToString(), Requested = plan.Lock.ToString()
        };

        if (plan.Before != plan.Lock)
        {
            await game.SetLockAsync(playerId, plan.Term, plan.Lock, cancellationToken);
        }

        var now = await game.ReadLockAsync(playerId, plan.Term, cancellationToken);
        change.After = now?.Current?.ToString();
        change.Reached = now?.Current == plan.Lock;
        change.Note = change.Reached ? null : "The game didn't take the lock.";
        return change;
    }

    // Why the padlock can't be set so, or null.
    private static string? LockProblem(string name, ContractLock padlock, ContractTermLock wanted)
    {
        if (!padlock.Editable)
        {
            return $"The game greys out the lock on '{name}'.";
        }

        return padlock.Allowed.Count > 0 && !padlock.Allowed.Contains(wanted)
            ? $"'{name}' can't be {wanted}; the game offers {string.Join(", ", padlock.Allowed)}."
            : null;
    }

    private static string LockName(ContractMainTerm term)
    {
        return term switch
        {
            ContractMainTerm.Wage => "wageLock",
            ContractMainTerm.Length => "lengthLock",
            ContractMainTerm.LoyaltyBonus => "loyaltyBonusLock",
            _ => "agentFeeLock"
        };
    }

    private static string TermName(ContractCashTermKind kind)
    {
        return kind switch
        {
            ContractCashTermKind.Wage => "wage",
            ContractCashTermKind.LoyaltyBonus => "loyaltyBonus",
            _ => "agentFee"
        };
    }

    private static string? ShownOf(ContractTerms? terms, ContractCashTermKind kind)
    {
        return kind switch
        {
            ContractCashTermKind.Wage => terms?.Wage,
            ContractCashTermKind.LoyaltyBonus => terms?.LoyaltyBonus,
            _ => terms?.AgentFee
        };
    }

    private static string AmountText(long amount)
    {
        return amount.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    private static string Partly(ContractTermsChange change)
    {
        return change.Changes.Count == 0
            ? ""
            : $" Changed before that: {string.Join(", ", change.Changes.Select(item => $"{item.Term} to '{item.After}'"))}.";
    }

    private static Result<ContractTermsChange> RefuseTerms(string reason)
    {
        return Result.Fail<ContractTermsChange>(new ValidationError("terms", [reason]));
    }

    private static ContractTalksAgent? AgentAt(ContractTalks talks)
    {
        return talks.Stage == ContractTalksStage.Contract ? talks.ContractAgent : talks.PromisesAgent;
    }

    private static string Described(ContractTalksAction action)
    {
        return action.Enabled ? $"'{action.Title}'" : $"'{action.Title}' (greyed out)";
    }

    // The agent's lines after the press that weren't there before (the talk only grows while it lasts).
    private static IEnumerable<string> NewLines(ContractTalksAgent? before, ContractTalksAgent? after)
    {
        var known = before?.Lines.Count ?? 0;
        return (after?.Lines ?? []).Skip(after?.Lines.Count >= known ? known : 0)
            .Where(line => !line.FromManager)
            .Select(line => line.Text);
    }

    // As the game writes them, its spaces in money ("Kr 1 350 000") being no-break ones.
    private static bool Same(string? shown, string? given)
    {
        return shown is not null && given is not null
               && string.Equals(Spaced(shown), Spaced(given), StringComparison.CurrentCultureIgnoreCase);
    }

    private static string Spaced(string text)
    {
        return string.Join(' ', text.Replace(' ', ' ').Replace(' ', ' ').Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    private static Result<ContractTalksPress> Refuse(string reason)
    {
        return Result.Fail<ContractTalksPress>(new ValidationError("button", [reason]));
    }

    public async Task<Result<ContractTalks>> GetAsync(int playerId, CancellationToken cancellationToken = default)
    {
        try
        {
            if (await game.ReadAsync(playerId, cancellationToken) is not { } talks)
            {
                return Result.Fail<ContractTalks>(new EntityDoesNotExistError());
            }

            talks.Stage = StageOf(talks);
            talks.Notes.AddRange(Notes(talks));
            return Result.Ok(talks);
        }
        catch (GameUnavailableException exception)
        {
            return Result.Fail<ContractTalks>(new GameUnavailableError(exception.Message));
        }
    }

    private static ContractTalksStage StageOf(ContractTalks talks)
    {
        if (talks.Willing == false)
        {
            return ContractTalksStage.Unwilling;
        }

        return talks.PromisesAgreed == true || talks.RequiresPromises == false ? ContractTalksStage.Contract : ContractTalksStage.Promises;
    }

    private static IEnumerable<string> Notes(ContractTalks talks)
    {
        if (talks.Stage == ContractTalksStage.Unwilling)
        {
            yield return "He won't talk to the club now" +
                         (string.IsNullOrWhiteSpace(talks.Willingness) ? "." : $": {OneLine(talks.Willingness)}");
        }

        if (!UnderWay(talks))
        {
            yield return "Nothing shows talks under way (no line of the manager's in the agent's talk, no promises agreed): " +
                         "the game shows what his agent would open with.";
        }

        if (talks.Stage == ContractTalksStage.Promises)
        {
            yield return "The promises come first: the contract terms are what his agent would ask once they are agreed.";
        }

        yield return "Read only: the talks were not opened, and nothing was changed.";
    }

    // The game writes its reasons as paragraphs.
    private static string OneLine(string text)
    {
        return string.Join(' ', text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }

    private static bool UnderWay(ContractTalks talks)
    {
        return talks.PromisesAgreed == true
               || new[] { talks.PromisesAgent, talks.ContractAgent }.Any(agent => agent?.Lines.Any(line => line.FromManager) == true);
    }
}
