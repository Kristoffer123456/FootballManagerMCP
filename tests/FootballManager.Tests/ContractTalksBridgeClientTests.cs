using FootballManager.Infrastructure.Clients;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace FootballManager.Tests;

// Sævar Atli Magnússon's talks with Brann as the plugin answered them (09/12/2026, game date 5.9.2028), cut down: the
// promises agreed and the contract stage under way. Records come in the client's order (the player, the promises
// session, the contract session), lists too (the promises, the bonuses and clauses).
public class ContractTalksBridgeClientTests
{
    private const int Saevar = 39053304;

    private const string Player = """
        { "values": { "UniqueId": 39053304, "Name": "Sævar Atli Magnússon", "RequiresPreContractPromisesNegotiations": false } }
        """;

    private const string Promises = """
        { "values": {
          "SpeakTo.Actions": { "IsValid": true,
            "ActionsForButtonsList": [ { "ActionTitle": "Forhandle om kontrakt", "IsDisabled": false, "IsExitButton": false,
              "Recommended": true, "Event": 140, "ConfirmationDialogData": {} } ],
            "PrimaryNpcWithActions": { "SpeechBubbleHistory": [
              { "DisplayString": "Forhandle om kontrakt", "IsHuman": true, "Severity": 0 },
              { "DisplayString": "Jeg er glad for at de innledende samtalene er unnagjort.", "IsHuman": false, "Severity": 1 } ] } },
          "NegotiationPatience": { "NegotiationPatienceStatus": 4, "NegotiationPatienceValue": 100 },
          "IsWillingToEnterNegotiations": true,
          "UnwillingToEnterNegotiationsDescription": "Min klient går gjerne videre nå.",
          "AgreedPlayingTime": { "PropertyValue": 2, "DisplayValue": "Viktig spiller" },
          "PossiblePlayingTimesAndPromises": [
            { "RowData": { "PropertyValue": { "#1885431408": true, "#1986096245": 2029 }, "DisplayValue": "Spilletid i 2029" } },
            { "RowData": { "PropertyValue": { "#1885431408": false, "#1986096245": 202 }, "DisplayValue": "Skal gi spiller rollen som frisparktaker" }, "Disabled": true } ] } }
        """;

    private const string Contract = """
        { "values": {
          "SpeakTo.Actions": { "IsValid": true,
            "ActionsForButtonsList": [
              { "ActionTitle": "Avlys forhandlinger", "IsDisabled": false, "IsExitButton": true, "Recommended": false, "Event": 811955833,
                "ConfirmationDialogData": { "Title": "Avlys forhandlinger", "Description": "Er du sikker på at du ønsker å avlyse forhandlingene?" } },
              { "ActionTitle": "Sluttfør avtale", "IsDisabled": false, "IsExitButton": false, "Recommended": true, "Event": 41,
                "ConfirmationDialogData": {} } ],
            "PrimaryNpcWithActions": { "SpeechBubbleHistory": [
              { "DisplayString": "I tråd med våre tidligere diskusjoner så er dette min klients første krav til kontrakten:", "IsHuman": false } ] } },
          "NegotiationPatience": { "NegotiationPatienceStatus": 0, "NegotiationPatienceValue": 100 },
          "HasPreContractPromises": true,
          "Wage": { "DisplayValue": "Kr 1 350 000 p/å", "PropertyValue": 2060 },
          "EndDate": { "PropertyValue": 266300672, "DisplayValue": "3 år (Sep 2028 - Des 2031)" },
          "EndDateComponentInfo": { "BaseComponentData": { "IsDisabled": false }, "IsHidden": false, "PossibleValues": [
            { "PropertyValue": 265907712, "DisplayValue": "4 måneder (Sep 2028 - Des 2028)" },
            { "PropertyValue": 266300672, "DisplayValue": "3 år (Sep 2028 - Des 2031)" } ] },
          "LoyaltyBonus": { "DisplayValue": "Kr 530 000", "PropertyValue": 41922 },
          "AgentFee": { "DisplayValue": "Kr 50 000", "PropertyValue": 3983 },
          "ContractNegotiationOfferAnnualValue": "Kr 1,3mill årlig",
          "ContractNegotiationWageBudgetImpactSummary": "2 % av totalt Kr 57,5mill budsjett",
          "ContractNegotiationOfferedWageRank": "11.",
          "ContractNegotiationYearlyWageRise": "",
          "ContractNegotiationRemainingWageBudget": "Kr 12,1mill p/å",
          "ContractNegotiationAverageWageForPlayingTime": "Kr 2,63mill p/å",
          "ContractNegotiationKeyInformation": [ "Kontrakten vil begynne den 5.9.2028", "Kontraktslengden er 3 år og utløper 31.12.2031" ],
          "BonusesCanAdd": [
            { "RowData": { "PropertyValue": { "#1130458989": 0, "#1131373428": 32 }, "DisplayValue": "Kampbonus" }, "Disabled": true,
              "Hint": "Denne klausulen er allerede inkludert i kontrakten" },
            { "RowData": { "PropertyValue": { "#1130458989": 0, "#1131373428": 39 }, "DisplayValue": "Assistbonus" } } ],
          "ClausesCanAdd": [
            { "RowData": { "PropertyValue": { "#1131373428": 3, "#1131376246": -1 }, "DisplayValue": "Årlig lønnsøkning" } },
            { "RowData": { "PropertyValue": { "#1131373428": 10, "#1131376246": -1 }, "DisplayValue": "Målbonus på sesongbasis" }, "ChildList": [
              { "RowData": { "PropertyValue": { "#1131373428": 10, "#1131376246": 5 }, "DisplayValue": "5 mål" } },
              { "RowData": { "PropertyValue": { "#1131373428": 10, "#1131376246": 10 }, "DisplayValue": "10 mål" }, "Disabled": true } ] } ] } }
        """;

    private const string PromiseRows = """
        { "count": 1, "items": [ { "values": {
          "Name": "Klubbens langsiktige målsettinger er:",
          "PromiseLinkedValue": { "PropertyValue": 17, "DisplayValue": "Kjemp om å vinne en hjemlig cup i 2029" },
          "PromisePossibleLinkedValues": [], "PromiseRequiresLinkedValue": true,
          "PromiseAdditionalNotes": "Ønsker å se fremgang med hensyn til klubbens langsiktige ambisjoner.",
          "PromiseCanBeRemoved": true, "PromiseLockStatus": 0 } } ] }
        """;

    private const string AddOns = """
        { "count": 2, "items": [
          { "values": { "Name": "Kampbonus", "AddOnCashValue": { "DisplayValue": "Kr 5 250", "PropertyValue": 412 }, "AddOnNumericValue": {},
            "AddOnCanBeRemoved": true } },
          { "values": { "Name": "Målbonus på sesongbasis", "AddOnCashValue": { "DisplayValue": "Kr 77 500", "PropertyValue": 6077 },
            "AddOnNumericValue": { "PropertyValue": 10, "DisplayValue": "10 mål" }, "AddOnCanBeRemoved": true } } ] }
        """;

    [Fact]
    public async Task The_agent_his_talk_and_his_buttons_are_read_for_each_stage()
    {
        var talks = (await Read())!;

        Assert.Equal(("Sævar Atli Magnússon", false, true, true), (talks.Name, talks.RequiresPromises, talks.PromisesAgreed, talks.Willing));
        Assert.Equal([true, false], talks.PromisesAgent!.Lines.Select(line => line.FromManager));
        Assert.Equal("Forhandle om kontrakt", Assert.Single(talks.PromisesAgent.Actions).Title);

        var cancel = talks.ContractAgent!.Actions[0];
        Assert.Equal(("Avlys forhandlinger", true, false), (cancel.Title, cancel.EndsTalks, cancel.Recommended));
        Assert.Equal("Er du sikker på at du ønsker å avlyse forhandlingene?", cancel.Confirmation);
        Assert.Null(talks.ContractAgent.Actions[1].Confirmation);
        Assert.Equal(100, talks.ContractAgent.Patience);
    }

    [Fact]
    public async Task The_promises_are_read_with_their_values_and_what_may_be_added()
    {
        var talks = (await Read())!;

        Assert.Equal("Viktig spiller", talks.PlayingTime);
        var promise = Assert.Single(talks.Promises);
        Assert.Equal(("Kjemp om å vinne en hjemlig cup i 2029", true), (promise.Value, promise.RequiresValue));
        Assert.Equal(["Spilletid i 2029"], talks.PromisesCanAdd);
    }

    [Fact]
    public async Task The_terms_are_read_as_the_game_shows_them()
    {
        var terms = (await Read())!.Terms!;

        Assert.Equal(("Kr 1 350 000 p/å", "3 år (Sep 2028 - Des 2031)"), (terms.Wage, terms.Length));
        Assert.Equal(["4 måneder (Sep 2028 - Des 2028)", "3 år (Sep 2028 - Des 2031)"], terms.LengthOptions);
        Assert.Equal(("Kr 530 000", "Kr 50 000", "11."), (terms.LoyaltyBonus, terms.AgentFee, terms.WageRank));
        Assert.Null(terms.YearlyWageRise);
        Assert.Equal([null, "10 mål"], terms.AddOns.Select(addOn => addOn.Condition));
        Assert.Equal(2, terms.KeyInformation.Count);
    }

    [Fact]
    public async Task Only_what_may_still_be_added_is_offered_grouped_entries_by_their_group()
    {
        var terms = (await Read())!.Terms!;

        Assert.Equal(["Assistbonus"], terms.BonusesCanAdd);
        Assert.Equal(["Årlig lønnsøkning", "Målbonus på sesongbasis: 5 mål"], terms.ClausesCanAdd);
    }

    [Fact]
    public async Task A_player_no_list_holds_is_not_read()
    {
        var game = new QueuedHandler([Player], [PromiseRows]);

        Assert.Null(await new ContractTalksBridgeClient(Bridge(game), new Places(null), Substitute.For<Application.Interfaces.IScoutingEditorGameClient>(), new GameDialogs(Bridge(game))).ReadAsync(Saevar));
        Assert.Equal((0, 0), (game.RecordReads, game.ListReads));
    }

    [Fact]
    public async Task Talks_the_game_did_not_answer_are_unavailable_not_empty()
    {
        const string pending = """{ "values": {}, "pending": ["SpeakTo.Actions"] }""";
        var game = new QueuedHandler([Player, pending], [PromiseRows]);

        await Assert.ThrowsAsync<Application.Exceptions.GameUnavailableException>(
            () => new ContractTalksBridgeClient(Bridge(game), new Places(Place()), Substitute.For<Application.Interfaces.IScoutingEditorGameClient>(), new GameDialogs(Bridge(game))).ReadAsync(Saevar));
    }

    private static Task<Domain.Contracts.ContractTalks?> Read()
    {
        var game = new QueuedHandler([Player, Promises, Contract], [PromiseRows, AddOns]);
        return new ContractTalksBridgeClient(Bridge(game), new Places(Place()), Substitute.For<Application.Interfaces.IScoutingEditorGameClient>(), new GameDialogs(Bridge(game))).ReadAsync(Saevar);
    }

    private static PlayerPlace Place()
    {
        return new PlayerPlace("Human", $"Club.MainTeam.Players[UniqueId={Saevar}]");
    }

    private static GameBridge Bridge(HttpMessageHandler game)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(GameBridge.HttpClientName).Returns(_ => new HttpClient(game) { BaseAddress = new Uri("http://localhost:5121") });
        return new GameBridge(factory, NullLogger<GameBridge>.Instance);
    }

    private sealed class Places(PlayerPlace? place) : IPlayerPlaces
    {
        public Task<PlayerPlace?> PlaceOfAsync(int playerId, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(place);
        }
    }
}
