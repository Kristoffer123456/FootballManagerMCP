using System.Net;
using System.Text;
using FootballManager.Application.Exceptions;
using FootballManager.Application.Interfaces;
using FootballManager.Domain.Contracts;
using FootballManager.Infrastructure.Clients;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace FootballManager.Tests;

// Torjus Østervold Mellingen's contract on the table as the plugin answered it (09/12/2026, the test save), cut down,
// and the writes that change it: /set of a term to a preset or an offered length, /native of the + and - events.
public class ContractTermsBridgeClientTests
{
    private const int Mellingen = 2000541585;

    private const string Wage = """
        { "values": {
          "Wage": { "DisplayValue": "Kr 370 000 p/å", "PropertyValue": 567 },
          "WeeklyWageComponentInfo.CashSelectionIdentifier": 8,
          "WeeklyWageComponentInfo.CashSelectionIntervalsInfo": { "CanDecrementValue": true, "CanIncrementValue": false,
            "ForeignValue": { "DisplayValue": "Kr 370 000 p/å", "PropertyValue": 370000 },
            "IntervalValues": [ { "DisplayValue": "Kr 65 000 p/å", "PropertyValue": 100 },
                                { "DisplayValue": "Kr 370 000 p/å", "PropertyValue": 567 } ] },
          "WeeklyWageComponentInfo.BaseComponentData": { "DisableLock": false, "HasInvalidOrDisabledReason": true,
            "InvalidOrDisabledReason": "Under minstebeløp", "IsDisabled": false, "State": 1 },
          "WeeklyWageComponentInfo.IsHidden": false } }
        """;

    private const string Lengths = """
        { "values": { "EndDateComponentInfo.PossibleValues": [
          { "PropertyValue": 266169600, "DisplayValue": "2 år (Sep 2028 - Des 2030)" },
          { "PropertyValue": 266300672, "DisplayValue": "3 år (Sep 2028 - Des 2031)" } ] } }
        """;

    private const string Written = """{ "path": "x", "changed": true }""";

    [Fact]
    public async Task A_money_term_is_read_with_its_amount_steps_and_presets()
    {
        var game = new Recorder(Wage);

        var wage = (await Client(game).ReadCashTermAsync(Mellingen, ContractCashTermKind.Wage))!;

        Assert.Equal((8u, 567L, 370_000L, "Kr 370 000 p/å"), (wage.Identifier, wage.Value, wage.Amount, wage.Shown));
        Assert.Equal((false, true, true, "Under minstebeløp"), (wage.CanRaise, wage.CanLower, wage.Editable, wage.Warning));
        Assert.Equal([100L, 567L], wage.Presets.Select(preset => preset.Value));
        Assert.Contains("ref=BuyingClub:Human/Club", game.Requests[0], StringComparison.Ordinal);
        Assert.Contains("base=Club.MainTeam.Players[UniqueId=2000541585].ContractEditSession", game.Requests[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_term_the_game_did_not_answer_is_unavailable()
    {
        var game = new Recorder("""{ "values": {}, "pending": ["Wage"] }""");

        await Assert.ThrowsAsync<GameUnavailableException>(
            () => Client(game).ReadCashTermAsync(Mellingen, ContractCashTermKind.Wage));
    }

    [Fact]
    public async Task A_preset_is_set_as_its_dropdown_sets_it()
    {
        var game = new Recorder(Written);

        await Client(game).SelectCashPresetAsync(Mellingen, Term(ContractCashTermKind.LoyaltyBonus, 64), 22271);

        var write = Assert.Single(game.Requests);
        Assert.StartsWith("POST /set?", write, StringComparison.Ordinal);
        Assert.Contains("path=LoyaltyBonus&value=@LoyaltyBonusComponentInfo.CashSelectionIntervalsInfo.IntervalValues[PropertyValue=22271]",
            write, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_step_is_the_event_its_button_sends()
    {
        var game = new Recorder(Written);

        await Client(game).StepCashTermAsync(Mellingen, Term(ContractCashTermKind.Wage, 8), raise: false);

        var write = Assert.Single(game.Requests);
        Assert.StartsWith("POST /native?", write, StringComparison.Ordinal);
        Assert.Contains("event=EventFmxDecrementCashValue&field=Data:u:8&template=none", write, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_length_is_set_to_the_offered_one_with_that_label()
    {
        var game = new Recorder(Lengths, Written);

        Assert.True(await Client(game).SetLengthAsync(Mellingen, "3 år (Sep 2028 - Des 2031)"));

        Assert.Contains("path=EndDate&value=@EndDateComponentInfo.PossibleValues[PropertyValue=266300672]",
            game.Requests[1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_length_not_offered_is_not_written()
    {
        var game = new Recorder(Lengths, Written);

        Assert.False(await Client(game).SetLengthAsync(Mellingen, "5 år (Sep 2028 - Des 2033)"));

        Assert.Single(game.Requests);
    }

    [Fact]
    public async Task A_player_found_by_his_id_is_looked_for_once_a_request()
    {
        var places = new Places(new PlayerPlace("Human", $"Club.MainTeam.Players[UniqueId={Mellingen}]"));
        var client = Client(new Recorder(Wage), places);

        await client.ReadCashTermAsync(Mellingen, ContractCashTermKind.Wage);
        await client.StepCashTermAsync(Mellingen, Term(ContractCashTermKind.Wage, 8), raise: true);
        await client.ReadCashTermAsync(Mellingen, ContractCashTermKind.Wage);

        Assert.Equal(1, places.Lookups);
    }

    [Fact]
    public async Task A_player_found_by_his_place_in_the_search_is_looked_for_each_time()
    {
        var places = new Places(new PlayerPlace("Human", "ScoutingInfo.PlayerSearch.Results[3]", SearchType: 2));
        var client = Client(new Recorder(Wage), places);

        await client.ReadCashTermAsync(Mellingen, ContractCashTermKind.Wage);
        await client.ReadCashTermAsync(Mellingen, ContractCashTermKind.Wage);

        Assert.Equal(2, places.Lookups);
    }

    // His bonuses and clauses as the plugin answered them on 09/12/2026, cut down: a bonus with an amount, a yearly wage
    // rise with a percentage and no amount, and one of two clauses that share a name.
    private const string AddOnList = """
        { "count": 3, "items": [
          { "values": { "Name": "Kampbonus", "AddOnCashValue": { "DisplayValue": "Kr 4 600", "PropertyValue": 365 },
            "AddOnNumericValue": {}, "AddOnCanBeRemoved": true,
            "AddOnPossibleCashValues": { "CanDecrementValue": true, "CanIncrementValue": true,
              "ForeignValue": { "DisplayValue": "Kr 4 600", "PropertyValue": 4600 },
              "IntervalValues": [ { "DisplayValue": "Kr 10", "PropertyValue": 1 }, { "DisplayValue": "Kr 4 700", "PropertyValue": 371 } ] },
            "AddOnPossibleNumericValues": [],
            "BaseComponentData": { "IsDisabled": false, "InvalidOrDisabledReason": "" } } },
          { "values": { "Name": "Årlig lønnsøkning", "AddOnCashValue": {},
            "AddOnNumericValue": { "PropertyValue": 10, "DisplayValue": "10 %" }, "AddOnCanBeRemoved": true,
            "AddOnPossibleCashValues": {},
            "AddOnPossibleNumericValues": [ { "RowData": { "PropertyValue": 5, "DisplayValue": "5 %" } },
              { "RowData": { "PropertyValue": 10, "DisplayValue": "10 %" }, "Disabled": true },
              { "RowData": { "PropertyValue": 15, "DisplayValue": "15 %" } } ],
            "BaseComponentData": { "IsDisabled": false } } },
          { "values": { "Name": "Lønn etter antall ligakamper", "AddOnCashValue": { "DisplayValue": "Kr 750 000 p/å", "PropertyValue": 1147 },
            "AddOnNumericValue": { "PropertyValue": 20, "DisplayValue": "20 kamper" }, "AddOnCanBeRemoved": false,
            "AddOnPossibleCashValues": { "CanDecrementValue": true, "CanIncrementValue": false,
              "ForeignValue": { "PropertyValue": 750000 }, "IntervalValues": [] },
            "AddOnPossibleNumericValues": [], "BaseComponentData": { "IsDisabled": true } } } ] }
        """;

    // What the talks listed to be added, cut down: a greyed-out bonus, one that can be added, a clause, and a group whose
    // entries are greyed out or not.
    private const string Offers = """
        { "values": {
          "BonusesCanAdd": [
            { "RowData": { "PropertyValue": { "#1130458989": 0, "#1131373428": 32 }, "DisplayValue": "Kampbonus" }, "Disabled": true,
              "Hint": "Denne klausulen er allerede inkludert i kontrakten" },
            { "RowData": { "PropertyValue": { "#1130458989": 0, "#1131373428": 39 }, "DisplayValue": "Assistbonus" } } ],
          "ClausesCanAdd": [
            { "RowData": { "PropertyValue": { "#1131373428": 15, "#1131376246": -1 }, "DisplayValue": "Lønnsreduksjon for nedrykk fra øverste divisjon" } },
            { "RowData": { "PropertyValue": { "#1131373428": 13, "#1131376246": -1 }, "DisplayValue": "Lønn etter antall ligakamper" }, "ChildList": [
              { "RowData": { "PropertyValue": { "#1131373428": 13, "#1131376246": 5 }, "DisplayValue": "5 kamper" } },
              { "RowData": { "PropertyValue": { "#1131373428": 13, "#1131376246": 10 }, "DisplayValue": "10 kamper" }, "Disabled": true,
                "Hint": "Denne klausulen er allerede inkludert i kontrakten" },
              { "RowData": { "PropertyValue": { "#1131373428": 13, "#1131376246": 15 }, "DisplayValue": "15 kamper" } } ] } ] } }
        """;

    [Theory]
    [InlineData("Kr 745 000 p/å", 745_000L)]
    [InlineData("Kr 1 120 000 p/å", 1_120_000L)]
    [InlineData("Kr 0", 0L)]
    [InlineData("£6,500 p/w", 6_500L)]
    [InlineData("£1,250,000 p/a", 1_250_000L)]
    [InlineData("€1.250", 1_250L)]
    [InlineData("£1.25", null)]
    [InlineData("R$990 mil", null)]
    [InlineData("Kr 1,2 mill. p/å", null)]
    [InlineData("€1.5M", null)]
    [InlineData("Kr 500K", null)]
    [InlineData("", null)]
    public void An_amount_is_taken_as_shown_only_when_it_is_written_out(string shown, long? amount)
    {
        Assert.Equal(amount, ContractTalksBridgeClient.ShownAmount(shown));
    }

    [Fact]
    public async Task A_clause_a_preset_left_off_the_games_steps_is_read_at_the_amount_it_shows()
    {
        const string offGrid = """
            { "count": 1, "items": [ { "values": { "Name": "Lønn etter antall ligakamper",
              "AddOnCashValue": { "DisplayValue": "Kr 745 000 p/å", "PropertyValue": 1136 },
              "AddOnNumericValue": { "PropertyValue": 20, "DisplayValue": "20 kamper" }, "AddOnCanBeRemoved": true,
              "AddOnPossibleCashValues": { "CanDecrementValue": true, "CanIncrementValue": true,
                "ForeignValue": { "DisplayValue": "Kr 740 000 p/å", "PropertyValue": 740000 },
                "IntervalValues": [ { "DisplayValue": "Kr 745 000 p/å", "PropertyValue": 1136 } ] },
              "AddOnPossibleNumericValues": [], "BaseComponentData": { "IsDisabled": false } } } ] }
            """;

        var clause = Assert.Single((await Client(new Recorder(offGrid)).ReadAddOnsAsync(Mellingen))!).Cash!;

        Assert.Equal((745_000L, 745_000L), (clause.Amount, clause.Presets[0].Amount));
    }

    [Fact]
    public async Task Bonuses_and_clauses_are_read_with_their_amounts_and_conditions_in_the_games_order()
    {
        var addOns = (await Client(new Recorder(AddOnList)).ReadAddOnsAsync(Mellingen))!;

        Assert.Equal([0, 1, 2], addOns.Select(addOn => addOn.Index));
        var bonus = addOns[0].Cash!;
        Assert.Equal((ContractCashTermKind.AddOn, 0, 365L, 4_600L, true), (bonus.Kind, bonus.AddOn, bonus.Value, bonus.Amount, bonus.Editable));
        Assert.Equal([1L, 371L], bonus.Presets.Select(preset => preset.Value));
        Assert.Null(addOns[0].Condition);

        Assert.Null(addOns[1].Cash);
        Assert.Equal("10 %", addOns[1].Condition);
        Assert.Equal([5L, 10L, 15L], addOns[1].Conditions.Select(condition => condition.Value));

        Assert.Equal(("20 kamper", false, false, false), (addOns[2].Condition, addOns[2].CanBeRemoved, addOns[2].Cash!.CanRaise,
            addOns[2].Cash!.Editable));
    }

    [Fact]
    public async Task What_can_be_added_is_labelled_as_the_talks_list_it_greyed_out_entries_with_the_games_reason()
    {
        var offers = await Client(new Recorder(Offers)).ReadAddOnOffersAsync(Mellingen);

        Assert.Equal(
            [
                ("Kampbonus", false, true), ("Assistbonus", false, false), ("Lønnsreduksjon for nedrykk fra øverste divisjon", true, false),
                ("Lønn etter antall ligakamper: 5 kamper", true, false), ("Lønn etter antall ligakamper: 10 kamper", true, true),
                ("Lønn etter antall ligakamper: 15 kamper", true, false)
            ],
            offers.Select(offer => (offer.Label, offer.IsClause, offer.Disabled)));
        Assert.Equal("Denne klausulen er allerede inkludert i kontrakten", offers[0].Hint);
    }

    [Fact]
    public async Task A_groups_entry_is_added_by_sending_its_dropdown_row()
    {
        var game = new Recorder(Offers, Written);

        await Client(game).AddAddOnAsync(Mellingen, new ContractAddOnOffer { Label = "Lønn etter antall ligakamper: 15 kamper", IsClause = true });

        var write = game.Requests[1];
        Assert.StartsWith("POST /native?", write, StringComparison.Ordinal);
        Assert.Contains("base=Club.MainTeam.Players[UniqueId=2000541585].ContractEditSession&", write, StringComparison.Ordinal);
        Assert.Contains("event=EventFmxAddContractClause&field=Data:@ClausesCanAdd[DisplayValue=Lønn etter antall ligakamper].ChildList.2.RowData",
            write, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_bonus_is_added_by_its_own_row()
    {
        var game = new Recorder(Offers, Written);

        await Client(game).AddAddOnAsync(Mellingen, new ContractAddOnOffer { Label = "Assistbonus" });

        Assert.Contains("event=EventFmxAddContractBonus&field=Data:@BonusesCanAdd[DisplayValue=Assistbonus].RowData",
            game.Requests[1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task One_no_longer_offered_is_not_added()
    {
        var game = new Recorder(Offers, Written);

        await Assert.ThrowsAsync<GameRejectedException>(() =>
            Client(game).AddAddOnAsync(Mellingen, new ContractAddOnOffer { Label = "Målbonus", IsClause = false }));
        Assert.Single(game.Requests);
    }

    [Fact]
    public async Task A_bonus_or_clause_is_written_at_its_place_in_the_list()
    {
        var game = new Recorder(Written);
        var client = Client(game);
        var clause = new ContractAddOnEditor { Index = 2, Name = "Lønn etter antall ligakamper" };
        var amount = new ContractCashTerm { Kind = ContractCashTermKind.AddOn, AddOn = 2 };

        await client.RemoveAddOnAsync(Mellingen, clause);
        await client.SetAddOnConditionAsync(Mellingen, clause, 15);
        await client.SelectCashPresetAsync(Mellingen, amount, 371);
        await client.StepCashTermAsync(Mellingen, amount, raise: false);

        const string at = "base=Club.MainTeam.Players[UniqueId=2000541585].ContractEditSession.AddOnList[2]&";
        Assert.All(game.Requests, write => Assert.Contains(at, write, StringComparison.Ordinal));
        Assert.Contains("event=EventFmxRemoveAddOn&data=null&template=none", game.Requests[0], StringComparison.Ordinal);
        Assert.Contains("path=AddOnNumericValue&value=@AddOnPossibleNumericValues[PropertyValue=15].RowData", game.Requests[1],
            StringComparison.Ordinal);
        Assert.Contains("path=AddOnCashValue&value=@AddOnPossibleCashValues.IntervalValues[PropertyValue=371]", game.Requests[2],
            StringComparison.Ordinal);
        Assert.Contains("event=EventFmxDecrementCashValue&data=null&template=none", game.Requests[3], StringComparison.Ordinal);
    }

    private static ContractCashTerm Term(ContractCashTermKind kind, uint identifier)
    {
        return new ContractCashTerm { Kind = kind, Identifier = identifier };
    }

    private static ContractTalksBridgeClient Client(Recorder game, Places? places = null)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(GameBridge.HttpClientName).Returns(_ => new HttpClient(game) { BaseAddress = new Uri("http://localhost:5121") });
        var bridge = new GameBridge(factory, NullLogger<GameBridge>.Instance);
        return new ContractTalksBridgeClient(bridge,
            places ?? new Places(new PlayerPlace("Human", $"Club.MainTeam.Players[UniqueId={Mellingen}]")),
            Substitute.For<IScoutingEditorGameClient>(), new GameDialogs(bridge));
    }

    // Answers in turn, and keeps each request as "METHOD /path?query", unescaped.
    private sealed class Recorder(params string[] answers) : HttpMessageHandler
    {
        public List<string> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add($"{request.Method} {Uri.UnescapeDataString(request.RequestUri!.PathAndQuery)}");
            var answer = answers[Math.Min(Requests.Count - 1, answers.Length - 1)];

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(answer, Encoding.UTF8, "application/json")
            });
        }
    }

    private sealed class Places(PlayerPlace place) : IPlayerPlaces
    {
        public int Lookups { get; private set; }

        public Task<PlayerPlace?> PlaceOfAsync(int playerId, CancellationToken cancellationToken = default)
        {
            Lookups++;
            return Task.FromResult<PlayerPlace?>(place);
        }
    }
}
