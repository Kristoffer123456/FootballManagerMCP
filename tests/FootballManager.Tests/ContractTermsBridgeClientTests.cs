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

    private static ContractCashTerm Term(ContractCashTermKind kind, uint identifier)
    {
        return new ContractCashTerm { Kind = kind, Identifier = identifier };
    }

    private static ContractTalksBridgeClient Client(Recorder game, Places? places = null)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(GameBridge.HttpClientName).Returns(_ => new HttpClient(game) { BaseAddress = new Uri("http://localhost:5121") });
        return new ContractTalksBridgeClient(new GameBridge(factory, NullLogger<GameBridge>.Instance),
            places ?? new Places(new PlayerPlace("Human", $"Club.MainTeam.Players[UniqueId={Mellingen}]")),
            Substitute.For<IScoutingEditorGameClient>());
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
