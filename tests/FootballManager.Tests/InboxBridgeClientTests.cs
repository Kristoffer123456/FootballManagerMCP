using System.Net;
using System.Text;
using System.Text.Json;
using System.Web;
using FootballManager.Infrastructure.Clients;
using Mapster;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace FootballManager.Tests;

// What the inbox client asks the plugin for, and what a reply sends: by ids, events and paths, never a display text.
public class InboxBridgeClientTests
{
    // A message's buttons as the game lists them: one with its fields in a RowData of its own, one opening a panel.
    private const string Message = """
        { "values": { "UniqueId": 7, "NewsTitleString": "Motbud", "CanRespond": true, "NewsHasResponded": false,
          "SpeakTo.Actions": { "HasRequiredAction": true, "RecommendedActionIndex": 1, "ActionsForButtonsList": [
            { "RowData": { "ActionTitle": "Godta", "Event": 27, "ActionResponseId": 4, "ActionResponseValue": 1,
              "NewsAction": -1, "ConfirmationDialogData": { "Description": "Er du sikker?" } } },
            { "ActionTitle": "Avslå", "Event": 27, "ActionResponseId": 4, "ActionResponseValue": 2, "NewsAction": -1 },
            { "ActionTitle": "Forhandle", "Event": 0, "NewsAction": 7, "IsDisabled": true } ] } } }
        """;

    private const string Required = """{ "values": { "ManagerResponseRequiredCount": 2 } }""";

    static InboxBridgeClientTests()
    {
        new Infrastructure.Mappings.MappingConfig().Register(TypeAdapterConfig.GlobalSettings);
    }

    [Fact]
    public async Task The_options_are_read_from_the_message_selected_by_its_id()
    {
        var game = new AnsweringHandler(request => request.Query.Contains("ManagerResponseRequiredCount") ? Required : Message);

        var options = (await Client(game).GetMessageOptionsAsync(7))!;

        Assert.Contains(game.Queries, query => query["base"] == "HumanPortalFilteredMessages[UniqueId=7]");
        Assert.Equal((7, "Motbud", true, true, 2), (options.MessageId, options.Title, options.CanReply, options.HasRequiredAction, options.RequiredResponses));
        Assert.Equal(["Godta", "Avslå", "Forhandle"], options.Options.Select(option => option.Title));
        Assert.Equal((0, 27L, 4, 1, (int?)null, "Er du sikker?"),
            (options.Options[0].Index, options.Options[0].Event, options.Options[0].ResponseId, options.Options[0].ResponseValue,
                options.Options[0].NewsAction, options.Options[0].Confirmation));
        Assert.True(options.Options[1].IsRecommended);
        Assert.Equal((7, true), (options.Options[2].NewsAction, options.Options[2].IsDisabled));
    }

    [Fact]
    public async Task A_message_id_the_plugin_refuses_is_no_message()
    {
        var game = new AnsweringHandler(request => request.Query.Contains("UniqueId%3D") ? null : Required);

        Assert.Null(await Client(game).GetMessageOptionsAsync(999));
    }

    [Fact]
    public async Task A_reply_sends_the_buttons_native_event_to_the_messages_SpeakTo_record()
    {
        var game = new AnsweringHandler(_ => "{}");

        await Client(game).SendReplyAsync(7, 4, 2);

        var (path, query) = Assert.Single(game.Requests);
        Assert.Equal("/native", path);
        Assert.Equal("HumanPortalFilteredMessages[UniqueId=7]", query["base"]);
        Assert.Equal("EventFmxNewsResponseAction", query["event"]);
        Assert.Equal("Target:@SpeakTo", query["field"]);
        Assert.Equal(("none", "true"), (query["template"], query["confirm"]));

        using var data = JsonDocument.Parse(query["data"]!);
        Assert.Equal("Record", data.RootElement.GetProperty("$type").GetString());
        Assert.Equal("@NewsPersonSender", data.RootElement.GetProperty("NPC").GetString());
        Assert.Equal(4, data.RootElement.GetProperty("ActionResponseId").GetInt32());
        Assert.Equal(2, data.RootElement.GetProperty("ActionResponseValue").GetInt32());
        Assert.Equal("u:0", data.RootElement.GetProperty("ActionID").GetString());
    }

    private static InboxBridgeClient Client(HttpMessageHandler game)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(GameBridge.HttpClientName).Returns(_ => new HttpClient(game) { BaseAddress = new Uri("http://localhost:5121") });
        return new InboxBridgeClient(new GameBridge(factory, NullLogger<GameBridge>.Instance));
    }

    // Answers each request with what the function gives for its URL, or a 400 (the plugin refusing it) for null.
    private sealed class AnsweringHandler(Func<Uri, string?> answer) : HttpMessageHandler
    {
        public List<(string Path, System.Collections.Specialized.NameValueCollection Query)> Requests { get; } = [];

        public IEnumerable<System.Collections.Specialized.NameValueCollection> Queries => Requests.Select(request => request.Query);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            lock (Requests)
            {
                Requests.Add((request.RequestUri!.AbsolutePath, HttpUtility.ParseQueryString(request.RequestUri.Query)));
            }

            return Task.FromResult(answer(request.RequestUri!) is { } body
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") }
                : new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = new StringContent("No item of 'HumanPortalFilteredMessages' has UniqueId '999'.") });
        }
    }
}
