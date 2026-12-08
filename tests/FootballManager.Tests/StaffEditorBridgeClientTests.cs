using System.Net;
using System.Text;
using System.Text.Json;
using FootballManager.Application.Exceptions;
using FootballManager.Domain.Scouting;
using FootballManager.Domain.Staff;
using FootballManager.Infrastructure.Clients;
using FootballManager.Infrastructure.Constants;
using FootballManager.Infrastructure.Dtos.Scouting;
using FootballManager.Infrastructure.Mappings;
using Mapster;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace FootballManager.Tests;

// Ported from the viniciuscffreitas fork. The service picks an entry from the menu it read; the client reads the menu
// again to send it. The game can change the menu in between (the save guard copies the save first), so the client checks
// the entry is still the one picked, and sends it the way verified on FM27 for player menus: /native EventFmxDoAction.
public class StaffEditorBridgeClientTests
{
    private const int Coach = 7;
    private static readonly string[] LicenceA = ["Curso de treinador", "Licença A"];

    // The client maps the game's answers with the app's global Mapster config, as the app registers it at start.
    static StaffEditorBridgeClientTests()
    {
        new MappingConfig().Register(TypeAdapterConfig.GlobalSettings);
    }

    [Fact]
    public async Task The_entry_picked_is_sent_as_the_game_sends_it()
    {
        var plugin = new MenuPlugin(Course("Licença B", "Licença A"));

        await Client(plugin).RunMenuEntryAsync(Coach, StaffMenuAction.CoachingCourse, [0, 1], LicenceA);

        var write = Assert.Single(plugin.Writes);
        var query = Uri.UnescapeDataString(write.Query);
        Assert.Equal("/native", write.AbsolutePath);
        Assert.Contains("event=EventFmxDoAction", query);
        Assert.Contains("field=Data:@Items[0].ChildList.1.RowData.ActionData", query);
        Assert.Contains("template=none", query);
        Assert.Contains($"ctx=ID:u:{StaffConstants.CoachingCourseAction}", query);
    }

    [Fact]
    public async Task An_entry_that_changed_since_the_check_is_refused_and_nothing_is_sent()
    {
        var plugin = new MenuPlugin(Course("Licença B", "Licença Pro"));

        var refusal = await Assert.ThrowsAsync<GameRejectedException>(() =>
            Client(plugin).RunMenuEntryAsync(Coach, StaffMenuAction.CoachingCourse, [0, 1], LicenceA));

        Assert.Contains("Licença A", refusal.Message);
        Assert.Empty(plugin.Writes);
    }

    [Fact]
    public async Task An_entry_the_game_greyed_out_since_the_check_is_refused_and_nothing_is_sent()
    {
        var plugin = new MenuPlugin(Course("Licença B", "Licença A", lastDisabled: true));

        await Assert.ThrowsAsync<GameRejectedException>(() =>
            Client(plugin).RunMenuEntryAsync(Coach, StaffMenuAction.CoachingCourse, [0, 1], LicenceA));

        Assert.Empty(plugin.Writes);
    }

    [Fact]
    public async Task An_entry_the_menu_no_longer_reaches_is_refused_and_nothing_is_sent()
    {
        var plugin = new MenuPlugin(Course("Licença B"));

        await Assert.ThrowsAsync<GameRejectedException>(() =>
            Client(plugin).RunMenuEntryAsync(Coach, StaffMenuAction.CoachingCourse, [0, 1], LicenceA));

        Assert.Empty(plugin.Writes);
    }

    [Fact]
    public async Task An_entry_under_a_submenu_the_game_greyed_out_is_refused_and_nothing_is_sent()
    {
        var plugin = new MenuPlugin(Course("Licença B", "Licença A", topDisabled: true));

        await Assert.ThrowsAsync<GameRejectedException>(() =>
            Client(plugin).RunMenuEntryAsync(Coach, StaffMenuAction.CoachingCourse, [0, 1], LicenceA));

        Assert.Empty(plugin.Writes);
    }

    [Fact]
    public async Task An_action_the_game_no_longer_offers_is_refused_and_nothing_is_sent()
    {
        var plugin = new MenuPlugin(Course("Licença B", "Licença A"), actions: """{"values":{"Actions":{}}}""");

        await Assert.ThrowsAsync<GameRejectedException>(() =>
            Client(plugin).RunMenuEntryAsync(Coach, StaffMenuAction.CoachingCourse, [0, 1], LicenceA));

        Assert.Empty(plugin.Writes);
    }

    [Fact]
    public async Task The_menu_is_checked_by_the_read_right_before_the_send()
    {
        var plugin = new MenuPlugin(Course("Licença B", "Licença A"));

        await Client(plugin).RunMenuEntryAsync(Coach, StaffMenuAction.CoachingCourse, [0, 1], LicenceA);

        var send = plugin.Requests.FindIndex(request => request.Method == HttpMethod.Post);
        Assert.Contains($"props={ScoutingConstants.MenuItems}", Uri.UnescapeDataString(plugin.Requests[send - 1].RequestUri!.Query));
    }

    [Fact]
    public async Task Actions_the_game_didnt_answer_are_unknown_not_none()
    {
        var plugin = new MenuPlugin(Course("Licença B", "Licença A"), actions: """{"values":{},"pending":["Actions"]}""");

        await Assert.ThrowsAsync<GameUnavailableException>(() => Client(plugin).GetOfferedActionsAsync(Coach));
    }

    [Fact]
    public async Task Actions_the_game_failed_to_read_are_unknown_not_none()
    {
        var plugin = new MenuPlugin(Course("Licença B", "Licença A"), actions: """{"values":{},"errors":{"Actions":"Reading the value failed"}}""");

        await Assert.ThrowsAsync<GameUnavailableException>(() => Client(plugin).GetOfferedActionsAsync(Coach));
    }

    // Unlike the fork, an entry without an event (one that opens a panel or dialog) isn't sent through /contextaction.
    [Theory]
    [InlineData(99)]
    [InlineData(0)]
    public async Task An_entry_with_another_event_than_the_menus_own_is_refused_and_nothing_is_sent(int eventId)
    {
        var plugin = new MenuPlugin(Course("Licença B", "Licença A", lastEvent: eventId));

        await Assert.ThrowsAsync<GameRejectedException>(() =>
            Client(plugin).RunMenuEntryAsync(Coach, StaffMenuAction.CoachingCourse, [0, 1], LicenceA));

        Assert.Empty(plugin.Writes);
    }

    [Fact]
    public async Task A_sacking_whose_cost_changed_since_the_dry_run_is_refused_and_nothing_is_sent()
    {
        var plugin = new MenuPlugin(Sacking("Det vil koste klubben 2 mill kr."), actions: Offered(StaffConstants.DismissAction));

        var refusal = await Assert.ThrowsAsync<GameRejectedException>(() =>
            Client(plugin).RunMenuEntryAsync(Coach, StaffMenuAction.Dismiss, [0], ["Spark"], "Det vil koste klubben 1 mill kr."));

        Assert.Contains("2 mill", refusal.Message);
        Assert.Empty(plugin.Writes);
    }

    [Fact]
    public async Task A_sacking_whose_cost_is_still_the_approved_one_is_sent()
    {
        var plugin = new MenuPlugin(Sacking("Det vil koste\nklubben 2 mill kr."), actions: Offered(StaffConstants.DismissAction));

        await Client(plugin).RunMenuEntryAsync(Coach, StaffMenuAction.Dismiss, [0], ["spark"], "det vil koste klubben 2 mill kr.");

        Assert.Contains("field=Data:@Items[0].ActionData", Uri.UnescapeDataString(Assert.Single(plugin.Writes).Query));
    }

    [Fact]
    public async Task A_dialog_already_open_is_left_alone_and_nothing_is_sent()
    {
        var plugin = new MenuPlugin(Course("Licença B", "Licença A"), Dialog("Vil du lagre spillet?"));

        await Assert.ThrowsAsync<GameRejectedException>(() =>
            Client(plugin).RunMenuEntryAsync(Coach, StaffMenuAction.CoachingCourse, [0, 1], LicenceA));

        Assert.Empty(plugin.Writes);
    }

    [Fact]
    public async Task A_send_the_game_didnt_answer_is_unknown_not_unsent()
    {
        var plugin = new MenuPlugin(Course("Licença B", "Licença A")) { WriteTimesOut = true };

        await Assert.ThrowsAsync<GameAnswerLostException>(() =>
            Client(plugin).RunMenuEntryAsync(Coach, StaffMenuAction.CoachingCourse, [0, 1], LicenceA));
    }

    // The game greys out an advert already placed beside its RowData, not in it: {"RowData":{..., "Disabled":false},
    // "Disabled":true, "Hint":"A vaga já foi anunciada."} (the fork's test save, 18/11/2026).
    [Fact]
    public async Task An_entry_the_game_greys_out_beside_its_row_data_is_refused_and_nothing_is_sent()
    {
        var plugin = new MenuPlugin(GreyedBesideRowData());

        await Assert.ThrowsAsync<GameRejectedException>(() =>
            Client(plugin).RunMenuEntryAsync(Coach, StaffMenuAction.CoachingCourse, [0, 1], LicenceA));

        Assert.Empty(plugin.Writes);
    }

    [Fact]
    public void An_entry_the_game_greys_out_beside_its_row_data_reads_as_disabled()
    {
        var config = new TypeAdapterConfig();
        new MappingConfig().Register(config);
        var items = JsonSerializer.Deserialize<List<BridgeMenuItemDto>>(GreyedBesideRowData())!;

        var entry = items.Adapt<List<MenuEntry>>(config)[0].Children[1];
        Assert.True(entry.Disabled);
        Assert.False(entry.CanRun);
    }

    [Fact]
    public async Task A_job_advert_is_looked_for_on_the_first_team_then_the_club()
    {
        var plugin = new MenuPlugin("""[{"Text":"Trener","Event":44,"Disabled":false}]""", actions: Offered(StaffConstants.AdvertiseCoachingJobAction));

        await Client(plugin).RunMenuEntryAsync(null, StaffMenuAction.AdvertiseCoachingJob, [0], ["Trener"]);

        Assert.Contains(StaffConstants.ClubRecords[0], Uri.UnescapeDataString(Assert.Single(plugin.Writes).Query));
    }

    private static StaffEditorBridgeClient Client(MenuPlugin plugin)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(GameBridge.HttpClientName).Returns(_ => new HttpClient(plugin) { BaseAddress = new Uri("http://localhost:5121") });
        var bridge = new GameBridge(factory, NullLogger<GameBridge>.Instance);
        return new StaffEditorBridgeClient(bridge, new GameDialogs(bridge));
    }

    private static string Offered(uint actionId)
    {
        return "{\"values\":{\"Actions\":{\"#" + actionId + "\":{}}}}";
    }

    private static string Sacking(string cost)
    {
        return "[{\"Text\":\"Spark\",\"Event\":44,\"Disabled\":false,"
               + "\"ActionData\":{\"ConfirmationDialogData\":{\"Description\":" + JsonSerializer.Serialize(cost) + "}}}]";
    }

    private static string Course(string first, string? second = null, bool lastDisabled = false, bool topDisabled = false, int lastEvent = 44)
    {
        var levels = new List<string> { Level(first, lastDisabled && second is null, second is null ? lastEvent : 44) };

        if (second is not null)
        {
            levels.Add(Level(second, lastDisabled, lastEvent));
        }

        return $$"""[{"Text":"Curso de treinador","Event":0,"Disabled":{{(topDisabled ? "true" : "false")}},"ChildList":[{{string.Join(',', levels)}}]}]""";
    }

    private static string GreyedBesideRowData()
    {
        const string greyed = """{"RowData":{"Text":"Licença A","Event":44,"Disabled":false},"Disabled":true,"Hint":"A vaga já foi anunciada."}""";
        return $$"""[{"Text":"Curso de treinador","Event":0,"Disabled":false,"ChildList":[{{Level("Licença B", false)}},{{greyed}}]}]""";
    }

    private static string Level(string label, bool disabled, int eventId = 44)
    {
        return $$$"""{"RowData":{"Text":"{{{label}}}","Event":{{{eventId}}},"Disabled":{{{(disabled ? "true" : "false")}}}}}""";
    }

    // The game's Yes/No dialog as /ui lists it.
    private static string Dialog(string description)
    {
        return string.Join('\n',
            "[0] UIDocument on Modal",
            "  0/4 Panel#GenericModalDialog .panel--visible @0,0 800x600",
            "  0/4/1 SIText#dialog-title \"Bekreft\" @10,10 300x20",
            $"  0/4/2 SIText#dialog-description \"{description}\" @10,40 300x20",
            "  0/4/3 SIButton#buttons-button-primary-default \"Ja\" @10,80 100x20");
    }

    // The plugin as the client sees it: the coaching course offered on the staff member (or the given actions), the
    // given entries, and the given dialog open in the game's UI.
    private sealed class MenuPlugin(string items, string? dialog = null, string? actions = null) : HttpMessageHandler
    {
        public bool WriteTimesOut { get; init; }
        public List<Uri> Writes { get; } = [];
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            var url = Uri.UnescapeDataString(request.RequestUri!.PathAndQuery);

            if (request.Method == HttpMethod.Post)
            {
                if (WriteTimesOut)
                {
                    throw new TaskCanceledException("timed out");
                }

                Writes.Add(request.RequestUri!);
                return Answer("{}");
            }

            if (url.StartsWith("/ui", StringComparison.Ordinal))
            {
                return Answer(dialog ?? "[0] UIDocument on Main");
            }

            return url.Contains($"props={ScoutingConstants.MenuItems}")
                ? Answer($$$"""{"values":{"Items":{{{items}}}}}""")
                : Answer(actions ?? Offered(StaffConstants.CoachingCourseAction));
        }

        private static Task<HttpResponseMessage> Answer(string body)
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, body.StartsWith('{') ? "application/json" : "text/plain")
            });
        }
    }
}
