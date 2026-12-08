using System.Text.Json;
using FootballManager.Application.Interfaces;
using FootballManager.Application.Services;
using FootballManager.Domain.Status;
using FootballManager.Infrastructure.Constants;
using FootballManager.Infrastructure.Dtos.Status;

namespace FootballManager.Infrastructure.Clients;

// The Continue button through the plugin: /continue raises the event the button raises, and the continue reference's
// State says what the game does next. The message list is read from the screen, as the user sees it: a click on an
// unread row opens the message, which marks it read.
internal sealed class ContinueBridgeClient(GameBridge bridge) : IContinueGameClient
{
    private const string StatePath = "/get?root=continue&props=State";
    private const string ContinueEndpoint = "/continue";
    private const string UiPath = "/ui?maxDepth=100&visibleOnly=false";

    // An unread row's headline carries this class; the row is the button around it.
    private const string Headline = "SIText#MessageHeadline";
    private const string UnreadHeadline = "portal-messages-item-message-text-unread";

    private static readonly TimeSpan Poll = TimeSpan.FromSeconds(1);

    // How long the game may take to show it heard the press, and to process days.
    private static readonly TimeSpan StartWait = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan ProcessingWait = TimeSpan.FromMinutes(5);

    // At most this many messages are opened in one go.
    private const int MaxOpened = 60;

    public async Task<ContinueStatus> ReadAsync(CancellationToken cancellationToken = default)
    {
        var state = await bridge.GetJsonAsync<JsonElement>(StatePath, cancellationToken);
        var game = await bridge.GetRecordAsync<BridgeGameStateDto>(
            BridgeQuery.FromGame().Props([PreparationConstants.CurrentGameDate, PreparationConstants.GameProcessing]),
            cancellationToken);

        return new ContinueStatus
        {
            State = State(state),
            Date = game.Values.Date,
            IsProcessing = game.Values.IsProcessing ?? false
        };
    }

    public async Task<ContinueStatus> PressAsync(CancellationToken cancellationToken = default)
    {
        var before = await ReadAsync(cancellationToken);

        await bridge.WriteAsync<JsonElement>(BridgeQuery.Write(ContinueEndpoint, []), cancellationToken);

        // First the game shows it heard the press (another state or date, or processing), then it finishes.
        var now = before;
        var started = DateTime.UtcNow;

        while (DateTime.UtcNow - started < StartWait && !Moved(before, now))
        {
            await Task.Delay(Poll, cancellationToken);
            now = await ReadAsync(cancellationToken);
        }

        started = DateTime.UtcNow;

        while (DateTime.UtcNow - started < ProcessingWait && Busy(now))
        {
            await Task.Delay(Poll, cancellationToken);
            now = await ReadAsync(cancellationToken);
        }

        return now;
    }

    public async Task<List<string>> OpenUnreadMessagesAsync(CancellationToken cancellationToken = default)
    {
        var opened = new List<string>();
        string? last = null;

        while (opened.Count < MaxOpened)
        {
            var elements = await ElementsAsync(cancellationToken);

            var rows = UnreadRows(elements);

            if (rows.Count == 0)
            {
                break;
            }

            var row = rows[0];

            // A row that stays unread after its click won't open this way: stop rather than click it again and again.
            if (row.Button == last)
            {
                break;
            }

            await bridge.WriteAsync<JsonElement>(
                BridgeQuery.Write(TransferConstants.ClickEndpoint, [("path", row.Button), ("how", TransferConstants.ClickHow)]),
                cancellationToken);
            opened.Add(row.Title);
            last = row.Button;
            await Task.Delay(Poll, cancellationToken);
        }

        return opened;
    }

    /// <summary>The unread rows the message list shows, top first: each headline's text and the button around it.</summary>
    internal static List<(string Title, string Button)> UnreadRows(List<UiElementLine> elements)
    {
        var buttons = elements.Where(element => element.IsShown && element.IsButton).ToList();

        return elements
            .Where(element => element.IsShown && element.Type == Headline && element.Classes.Contains(UnreadHeadline))
            .Select(headline => (
                Title: headline.Text ?? "",
                Button: buttons.Where(button => headline.IsWithin(button.Path))
                    .OrderByDescending(button => button.Path.Length)
                    .FirstOrDefault()?.Path))
            .Where(row => row.Button is not null)
            .Select(row => (row.Title, row.Button!))
            .ToList();
    }

    internal static string? State(JsonElement answer)
    {
        return answer.TryGetProperty("values", out var values) && values.TryGetProperty("State", out var state)
                                                               && state.ValueKind == JsonValueKind.String
            ? state.GetString()
            : null;
    }

    private async Task<List<UiElementLine>> ElementsAsync(CancellationToken cancellationToken)
    {
        return (await bridge.GetTextAsync(UiPath, cancellationToken))
            .Split('\n')
            .Select(UiElementLine.Parse)
            .OfType<UiElementLine>()
            .ToList();
    }

    private static bool Moved(ContinueStatus before, ContinueStatus now)
    {
        return now.State != before.State || now.Date != before.Date || Busy(now);
    }

    private static bool Busy(ContinueStatus status)
    {
        return status.IsProcessing || status.State == GameAdvanceService.Processing;
    }
}
