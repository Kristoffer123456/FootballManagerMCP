namespace FootballManager.Domain.Transfers;

/// <summary>The game's transfer offer panel as it shows now (texts in the game's display language).</summary>
public class OfferPanel
{
    /// <summary>The player the offer is for, as the panel names him.</summary>
    public string? Player { get; set; }

    public string? Club { get; set; }

    /// <summary>The offer's fee as the panel's field holds it, in the game's currency units; null when unreadable.</summary>
    public long? Fee { get; set; }

    /// <summary>What the director of football says beside the offer: his starting point and suggested clauses.</summary>
    public List<string> Advice { get; set; } = [];

    /// <summary>Whether the panel offers to fill in the selling club's demands ("Foreslå vilkår").</summary>
    public bool CanSuggestTerms { get; set; }

    /// <summary>Whether it offers the director of football's suggestion ("Bruk Jonssons forslag").</summary>
    public bool CanUseDirectorSuggestion { get; set; }

    /// <summary>
    /// Whether it shows the club's demands already ("Aksepter krav" in place of "Foreslå vilkår"): the club stated them
    /// for an earlier offer, and the panel opens with them filled in.
    /// </summary>
    public bool ShowsClubDemands { get; set; }

    /// <summary>
    /// Whether the club has accepted the terms it shows already ("Budet vårt på ... er akseptert", with "Trekk tilbake
    /// bud" beside "Legg inn bud"): an earlier ask for its demands ended in agreement, and the panel reopens with those
    /// terms, waiting for the offer to be made.
    /// </summary>
    public bool ShowsAgreedTerms { get; set; }

    /// <summary>The panel's lines of terms: fee, transfer date, instalments, clauses.</summary>
    public List<OfferTerm> Terms { get; set; } = [];

    /// <summary>What the offer costs now, as the panel writes it ("Kr 12mill").</summary>
    public string? TransferCost { get; set; }

    /// <summary>What it may cost in all, instalments and clauses included, as the panel writes it ("Kr 49mill").</summary>
    public string? TotalCost { get; set; }

    /// <summary>Every text the panel shows, to tell what changed after a step.</summary>
    public List<string> Texts { get; set; } = [];
}
