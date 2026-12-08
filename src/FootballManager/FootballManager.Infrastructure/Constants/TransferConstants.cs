using System.Text.RegularExpressions;

namespace FootballManager.Infrastructure.Constants;

// Transfer offers, through the game's own panel (ported from the viniciuscffreitas fork). The player's menu entry "make
// offer" opens the transfer offer panel (OpenNewsActionPanelEvent, NewsAction 6). The panel is UI only: it's read from
// the /ui tree and its buttons pressed with /click.
internal static class TransferConstants
{
    public const int OfferPanelAction = 6;

    // The whole tree, hidden elements included: the fee's own field (its number) lies under the combobox's preview.
    // Deep enough for the panel's fee (depth 70 in the game).
    public const string UiPath = "/ui?maxDepth=100&visibleOnly=false";
    public const string ClickEndpoint = "/click";
    public const string ClickHow = "simulate";

    // A panel on screen; a closed one loses the visible class.
    public const string OfferPanel = "Panel#TransferOfferTool";
    public const string ShownPanel = "panel--visible";

    // The offer's addressee: the club, and the player in brackets.
    public const string OfferClub = "SIText#club-player-text";
    public const string OfferPlayer = "SIText#player-text";

    // The fee is the panel's first combobox: what it shows, its number field's text ("1000000"), and its − and +
    // buttons.
    public const string Combobox = "FMCombobox";
    public const string FeePreview = "si-combobox__preview-element";
    public const string FeeField = "SILongField";
    public const string FeeText = "TextElement";
    public const string LowerButton = "si-combobox__lower-button";
    public const string RaiseButton = "si-combobox__raise-button";

    // A short amount as the panel shows it: "Kr 1,05 mill", "Kr 990k" in Norwegian, "R$1.05 MI", "R$990 mil" in
    // Brazilian Portuguese. "mill" is tried before "mil": the first is millions, the second thousands.
    public static readonly Regex ShortAmount = new(
        @"(?<number>\d+([.,]\d+)?)\s*(?<unit>mill|MI|M|mil|k)\b", RegexOptions.CultureInvariant);

    public static readonly HashSet<string> Millions = ["mill", "MI", "M"];

    // The column of the staff member beside the panel (the director of football on an offer): what he says, and the
    // panel's own buttons, whose texts are in the game's display language.
    public const string SpeakerColumn = "TemplateContainer#SingleNPCPanel";
    public const string SpeakerName = "SIText#Name";
    public const string SpeakerJob = "SIText#Job";
    public const string PanelButton = "SIButton#StandardButton";

    // The panel's "make offer" button, as it reads in the languages seen: Norwegian (bokmål), Brazilian Portuguese.
    public static readonly string[] MakeOffer = ["Legg inn bud", "Fazer Proposta"];
}
