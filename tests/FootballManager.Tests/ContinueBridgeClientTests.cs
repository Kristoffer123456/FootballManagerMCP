using System.Text.Json;
using FootballManager.Infrastructure.Clients;

namespace FootballManager.Tests;

// The message list as FM27 27.1.1 shows it (Norwegian, 20.8.2028), paths shortened: each row is a button, its headline
// marked unread by a class of its own.
public class ContinueBridgeClientTests
{
    private static readonly string[] Lines =
    [
        "0/4/1 SIButton .sibutton .portal-messages-item-default-style-unread-property-1-message-property-2-default @57,229 422x47",
        "0/4/1/0/0/1/0/0/0 SIText#MessageHeadline .sitext .portal-messages-header-text .portal-messages-item-message-text-unread \"Fysiske tester\" @57,255 113x21",
        "0/4/2 SIButton .sibutton .portal-messages-item-default-style-unread-property-1-message-property-2-default @57,302 422x47",
        "0/4/2/0/0/1/0/0/0 SIText#MessageHeadline .sitext .portal-messages-header-text .portal-messages-item-message-text-read \"Taktikkråd\" @57,327 242x21",
        "0/4/3 SIButton .sibutton .portal-messages-item-default-style-unread-property-1-message-property-2-default @-50000,375 422x49",
        "0/4/3/0/0/1/0/0/0 SIText#MessageHeadline .sitext .portal-messages-item-message-text-unread \"Skjult\" @-50000,380 104x24"
    ];

    [Fact]
    public void Only_rows_on_screen_whose_headline_is_unread_are_opened_by_their_own_button()
    {
        var elements = Lines.Select(UiElementLine.Parse).OfType<UiElementLine>().ToList();

        Assert.Equal([("Fysiske tester", "0/4/1")], ContinueBridgeClient.UnreadRows(elements));
    }

    [Fact]
    public void The_state_is_the_continue_reference_s()
    {
        var answer = JsonDocument.Parse("""{"source":{"$type":"FM.UI.ContinueReference"},"values":{"State":"CanContinue"}}""");

        Assert.Equal("CanContinue", ContinueBridgeClient.State(answer.RootElement));
    }
}
