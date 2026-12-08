using FootballManager.Infrastructure.Clients;

namespace FootballManager.Tests;

// The transfer offer panel as FM27 27.1.1 lists it in Norwegian (Espen Aalberg, KFUM Oslo, 08/12/2026), its paths
// shortened but nested as in the game: the director of football's block holds his name, his lines and the panel's
// buttons; the assistant manager's advice sits in a block of its own.
public class TransferOfferPanelTests
{
    private static readonly string[] Lines =
    [
        "0 Panel#TransferOfferTool .panel .panel--visible @0,85 2090x1091",
        "0/1/9/0/0/0 SIText#primary-text .sitext .global-text-primary .body-md-strong \"Sum\" @701,256 29x18",
        "0/1/0 FMCombobox#combobox .si-combobox @1472,249 220x32",
        "0/1/0/0 SIText .sitext .si-combobox__preview-element \"Kr 3,75mill\" @1485,255 124x20",
        "0/1/0/1 SILongField .unity-long-field @1472,249 150x32",
        "0/1/0/1/0 TextElement .unity-text-element \"3750000\" @1485,256 124x18",
        "0/1/0/2 SIButton .sibutton .si-combobox__button .si-combobox__lower-button \"-\" @1624,249 32x32",
        "0/1/0/3 SIButton .sibutton .si-combobox__button .si-combobox__raise-button \"+\" @1659,249 32x32",
        "0/5/2/1/0 SIText#Name .sitext \"Joacim Jonsson\" link=0 @1819,102 105x21",
        "0/5/2/1/1 SIText#Job .sitext \"Sportsdirektør\" @1819,123 105x16",
        "0/5/2/2/0 SIText#text .sitext .body-md \"Speiderne våre mener Aalberg ville vært en strålende signering for framtiden.\" link=0 @1808,168 260x36",
        "0/5/2/2/1 SIText#text .sitext .body-md \"Til å begynne med vil jeg foreslå Kr 7mill nå og Kr 13mill i avdrag.\" @1808,299 256x36",
        "0/5/3/0 SIButton#StandardButton .sibutton @1771,469 327x43",
        "0/5/3/0/0 SIText#text .sitext .label-md \"Legg inn bud\" @1787,482 75x18",
        "0/5/3/1 SIButton#StandardButton .sibutton @1771,513 327x43",
        "0/5/3/1/0 SIText#text .sitext .label-md \"Foreslå vilkår\" @1787,526 77x18",
        "0/6/2/1/0 SIText#Name .sitext \"Jordi González\" link=0 @1819,607 116x21",
        "0/6/2/2/0 SIText .sitext .body-md \"Klubben har for tiden et høyere lønnsbudsjett enn lønnsutgifter.\" @1795,661 269x54"
    ];

    private static List<UiElementLine> Elements()
    {
        return Lines.Select(UiElementLine.Parse).OfType<UiElementLine>().ToList();
    }

    [Fact]
    public void The_fee_is_the_field_s_number_while_the_preview_shows_it()
    {
        Assert.Equal(3_750_000, TransferBridgeClient.Fee(Elements()));
    }

    [Fact]
    public void The_advice_is_the_director_of_football_s_lines_only()
    {
        Assert.Equal(
        [
            "Speiderne våre mener Aalberg ville vært en strålende signering for framtiden.",
            "Til å begynne med vil jeg foreslå Kr 7mill nå og Kr 13mill i avdrag."
        ], TransferBridgeClient.SpeakerLines(Elements()));
    }

    [Fact]
    public void Each_line_of_terms_is_its_label_and_its_row_s_texts_but_the_buttons()
    {
        var term = Assert.Single(TransferBridgeClient.Terms(Elements()));

        Assert.Equal(("Sum", "Kr 3,75mill | 3750000"), (term.Label, term.Value));
    }
}
