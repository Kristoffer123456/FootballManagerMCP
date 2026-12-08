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

    // The staff member beside the panel (the director of football on an offer): his name and job, and the panel's own
    // buttons, whose texts are in the game's display language.
    public const string SpeakerName = "SIText#Name";
    public const string SpeakerJob = "SIText#Job";
    public const string PanelButton = "SIButton#StandardButton";

    // The panel's lines of terms: each label, and four levels up the row holding it and what it's set to (seen in FM27
    // 27.1.1: "Sum" => "Kr 12mill | 12000000", "Overgangsdato" => "Øyeblikkelig").
    public const string TermLabel = "SIText#primary-text";
    public const string TermLabelClass = "body-md-strong";
    public const int TermRowLevels = 4;

    // The panel's totals at its foot: what it costs now, and in all with instalments and clauses.
    public const string TransferCost = "SIText#Text_TransferCostValue";
    public const string TotalCost = "SIText#Text_TotalCostValue";

    // The panel's buttons that fill its terms in, by label (Norwegian, seen in the game; no other language seen yet).
    // The director of football's names him: "Bruk Jonssons forslag".
    public static readonly string[] SuggestTerms = ["Foreslå vilkår"];
    public static readonly string[] AcceptDemands = ["Aksepter krav"];

    // Beside "Legg inn bud" once the club has accepted the terms in the panel ("Budet vårt på ... er akseptert").
    public static readonly string[] WithdrawOffer = ["Trekk tilbake bud"];
    public static readonly Regex UseDirectorSuggestion = new(@"^Bruk .+ forslag$", RegexOptions.CultureInvariant);

    // The panel has no button of its own that closes it ("Gå tilbake" at its foot undoes the last change to the terms):
    // the title bar's back button does, as it leaves any screen.
    public const string TitleBar = "Panel#OverviewTitleBar";
    public const string BackButton = "SIButton#BackButton";

    // The panel's "make offer" button, as it reads in the languages seen: Norwegian (bokmål), Brazilian Portuguese.
    public static readonly string[] MakeOffer = ["Legg inn bud", "Fazer Proposta"];
}
