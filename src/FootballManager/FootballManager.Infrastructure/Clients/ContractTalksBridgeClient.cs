using FootballManager.Application.Exceptions;
using FootballManager.Application.Interfaces;
using FootballManager.Domain.Contracts;
using FootballManager.Infrastructure.Constants;
using FootballManager.Infrastructure.Dtos;
using FootballManager.Infrastructure.Dtos.Contracts;

namespace FootballManager.Infrastructure.Clients;

// A player's contract talks with the user's club through the plugin, read on his own record where the scouting lookup
// reaches him: the game's two edit sessions (promises, contract), built for the user's club. Read only: nothing opens.
internal sealed class ContractTalksBridgeClient(GameBridge bridge, IPlayerPlaces places) : IContractTalksGameClient
{
    public async Task<ContractTalks?> ReadAsync(int playerId, CancellationToken cancellationToken = default)
    {
        if (await places.PlaceOfAsync(playerId, cancellationToken) is not { } place)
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
            AddOns = addOns.Items
                .Select(item => item.Values)
                .Where(addOn => !string.IsNullOrWhiteSpace(addOn.Name))
                .Select(addOn => new ContractAddOn
                {
                    Name = addOn.Name!,
                    Value = addOn.Cash?.DisplayValue,
                    Condition = Blank(addOn.Number?.DisplayValue),
                    CanBeRemoved = addOn.CanBeRemoved == true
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
