namespace FootballManager.Domain.Contracts;

/// <summary>
/// A player's contract talks with the user's club as the game holds them now, read on the player without opening the
/// talks: the promises he wants first, the contract terms, what his agent says and the agent's buttons. Where no talks
/// are under way the game shows what it would open with. Texts and money as the game shows them.
/// </summary>
public class ContractTalks
{
    public int PlayerId { get; set; }
    public required string Name { get; set; }

    /// <summary>
    /// Where the talks stand: Unwilling (he won't talk to the club now), Promises (the promises he wants agreed before
    /// the contract) or Contract (the contract terms).
    /// </summary>
    public ContractTalksStage Stage { get; set; }

    /// <summary>His contract talks begin with promises he wants agreed first (the game's pre-contract promises).</summary>
    public bool? RequiresPromises { get; set; }

    /// <summary>The promises are agreed and part of the contract on the table.</summary>
    public bool? PromisesAgreed { get; set; }

    /// <summary>Whether he is willing to talk to the club now.</summary>
    public bool? Willing { get; set; }

    /// <summary>What the game says about his willingness, e.g. why he won't talk.</summary>
    public string? Willingness { get; set; }

    /// <summary>The promises stage: what his agent says and the buttons he gives the user.</summary>
    public ContractTalksAgent? PromisesAgent { get; set; }

    /// <summary>The playing time the promises set, e.g. "Viktig spiller", or "Ingen valgt".</summary>
    public string? PlayingTime { get; set; }

    /// <summary>The promises on the table.</summary>
    public List<ContractPromise> Promises { get; set; } = [];

    /// <summary>Promises the club may still add.</summary>
    public List<string> PromisesCanAdd { get; set; } = [];

    /// <summary>The contract stage: what his agent says and the buttons he gives the user.</summary>
    public ContractTalksAgent? ContractAgent { get; set; }

    /// <summary>The contract on the table.</summary>
    public ContractTerms? Terms { get; set; }

    public List<string> Notes { get; set; } = [];
}

public enum ContractTalksStage
{
    Unwilling,
    Promises,
    Contract
}

/// <summary>An agent's side of one stage of the talks.</summary>
public class ContractTalksAgent
{
    /// <summary>The talk so far, oldest first.</summary>
    public List<ContractTalksLine> Lines { get; set; } = [];

    /// <summary>The buttons the agent gives the user now.</summary>
    public List<ContractTalksAction> Actions { get; set; } = [];

    /// <summary>How much patience he has left, 0 to 100.</summary>
    public int? Patience { get; set; }
}

/// <summary>One line of the talk.</summary>
public class ContractTalksLine
{
    /// <summary>The user's manager said it (his choice of button); otherwise the agent.</summary>
    public bool FromManager { get; set; }

    public required string Text { get; set; }
}

/// <summary>One of the agent's buttons.</summary>
public class ContractTalksAction
{
    /// <summary>The button's label, e.g. "Sluttfør avtale".</summary>
    public required string Title { get; set; }

    public bool Enabled { get; set; }

    /// <summary>The button the game recommends.</summary>
    public bool Recommended { get; set; }

    /// <summary>It ends the talks (cancels them).</summary>
    public bool EndsTalks { get; set; }

    /// <summary>What the game asks the user to confirm before it runs, when it asks.</summary>
    public string? Confirmation { get; set; }
}

/// <summary>A promise on the table.</summary>
public class ContractPromise
{
    public required string Name { get; set; }

    /// <summary>What it is set to, e.g. "Kjemp om å vinne en hjemlig cup i 2029", or "Ingen valgt".</summary>
    public string? Value { get; set; }

    /// <summary>It needs a value to be set.</summary>
    public bool RequiresValue { get; set; }

    /// <summary>What the game adds about it, e.g. the position and role he wants.</summary>
    public string? Notes { get; set; }

    public bool CanBeRemoved { get; set; }

    /// <summary>The values it can be set to.</summary>
    public List<string> Options { get; set; } = [];
}

/// <summary>The contract on the table.</summary>
public class ContractTerms
{
    /// <summary>The wage, e.g. "Kr 1 350 000 p/å".</summary>
    public string? Wage { get; set; }

    /// <summary>The contract's length, e.g. "3 år (Sep 2028 - Des 2031)".</summary>
    public string? Length { get; set; }

    /// <summary>The lengths it can be set to.</summary>
    public List<string> LengthOptions { get; set; } = [];

    public string? LoyaltyBonus { get; set; }
    public string? AgentFee { get; set; }

    /// <summary>The padlock on each main term; null where the game didn't say.</summary>
    public ContractTermLock? WageLock { get; set; }

    public ContractTermLock? LengthLock { get; set; }
    public ContractTermLock? LoyaltyBonusLock { get; set; }
    public ContractTermLock? AgentFeeLock { get; set; }

    /// <summary>The bonuses and clauses in it.</summary>
    public List<ContractAddOn> AddOns { get; set; } = [];

    /// <summary>What the offer is worth a year, e.g. "Kr 1,3mill årlig".</summary>
    public string? AnnualValue { get; set; }

    /// <summary>Its share of the wage budget, e.g. "2 % av totalt Kr 57,5mill budsjett".</summary>
    public string? WageBudgetImpact { get; set; }

    /// <summary>Where the wage would rank in the squad, e.g. "11.".</summary>
    public string? WageRank { get; set; }

    /// <summary>The yearly wage rise in it, e.g. "(10 % årlig økning)"; empty for none.</summary>
    public string? YearlyWageRise { get; set; }

    /// <summary>The wage budget left, e.g. "Kr 12,1mill p/å".</summary>
    public string? RemainingWageBudget { get; set; }

    /// <summary>The squad's average wage for the playing time promised.</summary>
    public string? AverageWageForPlayingTime { get; set; }

    /// <summary>The game's summary of the deal: start, length, status, the agent's fee.</summary>
    public List<string> KeyInformation { get; set; } = [];

    /// <summary>Bonuses the club may add, "group: entry" where the game groups them.</summary>
    public List<string> BonusesCanAdd { get; set; } = [];

    /// <summary>Clauses the club may add, "group: entry" where the game groups them.</summary>
    public List<string> ClausesCanAdd { get; set; } = [];
}

/// <summary>A bonus or clause in the contract.</summary>
public class ContractAddOn
{
    public required string Name { get; set; }

    /// <summary>Its money, e.g. "Kr 77 500".</summary>
    public string? Value { get; set; }

    /// <summary>What it turns on, e.g. "10 mål", where it has a condition.</summary>
    public string? Condition { get; set; }

    public bool CanBeRemoved { get; set; }

    /// <summary>Its padlock; null where the game didn't say.</summary>
    public ContractTermLock? Lock { get; set; }
}

/// <summary>One of the agent's buttons pressed in a player's contract talks, or what pressing it would do (a dry run).</summary>
public class ContractTalksPress
{
    public int PlayerId { get; set; }
    public required string Name { get; set; }

    /// <summary>The button, as the agent labels it, e.g. "Gjennomfør løfter".</summary>
    public required string Button { get; set; }

    /// <summary>The stage the button belongs to.</summary>
    public ContractTalksStage Stage { get; set; }

    /// <summary>The button was pressed in the game; false for a dry run.</summary>
    public bool Applied { get; set; }

    /// <summary>What the agent said after the press.</summary>
    public List<string> AgentReply { get; set; } = [];

    /// <summary>
    /// The game's own confirmation the button asks for (one that ends the talks), in the game's language: what
    /// expectedConfirmation must be to press it.
    /// </summary>
    public string? Confirmation { get; set; }

    /// <summary>The talks as they stand: after the press, or now for a dry run.</summary>
    public ContractTalks? Talks { get; set; }

    public List<string> Notes { get; set; } = [];
}

/// <summary>The contract's money terms the user can change in the talks: each has its own editor in the game.</summary>
public enum ContractCashTermKind
{
    Wage,
    LoyaltyBonus,
    AgentFee,

    /// <summary>A bonus's or clause's amount (its editor in the contract's list of them).</summary>
    AddOn
}

/// <summary>
/// One money term of the contract on the table as its editor in the game holds it: the amount in the user's currency,
/// what its + and - buttons can still do, and the game's presets (its dropdown).
/// </summary>
public class ContractCashTerm
{
    public ContractCashTermKind Kind { get; set; }

    /// <summary>The game's id for the editor, which its + and - carry (none for a bonus's or clause's).</summary>
    public uint Identifier { get; set; }

    /// <summary>For a bonus's or clause's amount: its place in the contract's list of them, as last read.</summary>
    public int? AddOn { get; set; }

    /// <summary>The term in the game's own unit, which its presets are given in.</summary>
    public long Value { get; set; }

    /// <summary>
    /// The term in the user's currency, as the talks show it (a wage for the period the save shows wages in, a year
    /// or a week). Where the game writes it out that is
    /// the amount it shows: one a preset gave can stand apart from the amount its steps reckon with (Kr 745 000 shown,
    /// Kr 740 000 to the steps).
    /// </summary>
    public long Amount { get; set; }

    /// <summary>As the talks show it, e.g. "Kr 1 350 000 p/å".</summary>
    public string? Shown { get; set; }

    public bool CanRaise { get; set; }
    public bool CanLower { get; set; }

    /// <summary>False when the game hides the editor or greys it out.</summary>
    public bool Editable { get; set; }

    /// <summary>What the game says of the term, e.g. "Under minstebeløp".</summary>
    public string? Warning { get; set; }

    /// <summary>The game's presets, in its own unit.</summary>
    public List<ContractCashPreset> Presets { get; set; } = [];
}

public class ContractCashPreset
{
    /// <summary>In the game's own unit.</summary>
    public long Value { get; set; }

    /// <summary>As the game shows it, e.g. "Kr 745 000 p/å".</summary>
    public string? Shown { get; set; }

    /// <summary>The amount it shows, in the user's currency; null when it isn't written out.</summary>
    public long? Amount { get; set; }
}

/// <summary>The terms the user wants in the contract on the table; those left out stay as they are.</summary>
public class ContractTermsRequest
{
    /// <summary>A wage in the user's currency, for the period the save shows wages in.</summary>
    public long? Wage { get; set; }

    /// <summary>One of the lengths the talks offer, e.g. "3 år" or "3 år (Sep 2028 - Des 2031)".</summary>
    public string? Length { get; set; }

    public long? LoyaltyBonus { get; set; }
    public long? AgentFee { get; set; }

    /// <summary>The padlocks to set on the main terms.</summary>
    public Dictionary<ContractMainTerm, ContractTermLock> Locks { get; set; } = [];

    /// <summary>Bonuses and clauses to add, remove or change, in this order.</summary>
    public List<ContractAddOnRequest> AddOns { get; set; } = [];
}

/// <summary>One bonus or clause to add to the contract on the table, remove from it, or change in it.</summary>
public class ContractAddOnRequest
{
    /// <summary>
    /// As get_contract_talks shows it: one in the contract ("Kampbonus", or "Lønn etter antall ligakamper: 10 kamper"
    /// where two share a name), or one that can be added ("Assistbonus", "Målbonus på sesongbasis: 5 mål").
    /// </summary>
    public required string Name { get; set; }

    /// <summary>add, remove or change (the default).</summary>
    public string? Action { get; set; }

    /// <summary>Its amount, in the user's currency.</summary>
    public long? Amount { get; set; }

    /// <summary>Its condition, one the game offers for it (e.g. "15 %" for a yearly wage rise).</summary>
    public string? Condition { get; set; }

    /// <summary>Its padlock.</summary>
    public ContractTermLock? Lock { get; set; }
}

/// <summary>
/// One bonus or clause of the contract on the table, as the talks' editor holds it: its amount's editor, the conditions
/// it can be set to, and its place in the game's list, which the writes address.
/// </summary>
public class ContractAddOnEditor
{
    /// <summary>Its place in the game's list as read; it shifts as bonuses and clauses come and go.</summary>
    public int Index { get; set; }

    public required string Name { get; set; }

    /// <summary>Its condition as the talks show it, e.g. "10 kamper" or "10 %".</summary>
    public string? Condition { get; set; }

    public bool CanBeRemoved { get; set; }

    /// <summary>Its amount's editor; null for one without an amount (a yearly wage rise is a percentage).</summary>
    public ContractCashTerm? Cash { get; set; }

    /// <summary>The conditions the game lets it be set to, its own included.</summary>
    public List<ContractAddOnCondition> Conditions { get; set; } = [];

    /// <summary>Its padlock; null where the game didn't say.</summary>
    public ContractLock? Lock { get; set; }
}

public class ContractAddOnCondition
{
    /// <summary>The condition in the game's own unit (games, goals, a percentage).</summary>
    public long Value { get; set; }

    public string? Shown { get; set; }
}

/// <summary>A bonus or clause the talks list to be added (greyed out or not).</summary>
public class ContractAddOnOffer
{
    /// <summary>As get_contract_talks lists it: "Assistbonus", or "group: entry" for a group's entry.</summary>
    public required string Label { get; set; }

    /// <summary>A clause (the talks' "Legg til klausul"), else a bonus ("Legg til bonus").</summary>
    public bool IsClause { get; set; }

    /// <summary>Greyed out in the game: already in the contract, or not allowed with what is.</summary>
    public bool Disabled { get; set; }

    /// <summary>Why the game greys it out.</summary>
    public string? Hint { get; set; }
}

/// <summary>The contract terms changed in a player's talks, or what would change (a dry run). Nothing is sent to his agent.</summary>
public class ContractTermsChange
{
    public int PlayerId { get; set; }
    public required string Name { get; set; }

    /// <summary>The terms were changed in the game; false for a dry run.</summary>
    public bool Applied { get; set; }

    public List<ContractTermChange> Changes { get; set; } = [];

    /// <summary>The talks as they stand: after the change, or now for a dry run.</summary>
    public ContractTalks? Talks { get; set; }

    public List<string> Notes { get; set; } = [];
}

public class ContractTermChange
{
    /// <summary>wage, length, loyaltyBonus or agentFee; or a bonus or clause, by its label (e.g. "Assistbonus").</summary>
    public required string Term { get; set; }

    /// <summary>The term as it was; null for a bonus or clause that wasn't in the contract.</summary>
    public string? Before { get; set; }

    /// <summary>What the user asked for: an amount, a length or a condition; for a bonus or clause also add or remove.</summary>
    public required string Requested { get; set; }

    /// <summary>What the game holds after the change; null for a dry run, or for a bonus or clause no longer in it.</summary>
    public string? After { get; set; }

    /// <summary>The game holds what was asked for; false where its steps allow only an amount near it.</summary>
    public bool Reached { get; set; }

    /// <summary>Why it isn't what was asked for, or what the game says of it.</summary>
    public string? Note { get; set; }
}

/// <summary>
/// How firmly the club holds a term, as the padlock beside it in the talks sets it. The game labels them "Kan
/// forhandles", "Kan delvis forhandles" and "Kan ikke forhandles" (read from the padlock's dropdown on 09/12/2026; a
/// bonus's or clause's also offers "Fjern og ekskluder", which removes it, and the length only the first and last). A
/// padlock tells his agent nothing until the contract is sent.
/// </summary>
public enum ContractTermLock
{
    Negotiable = 0,
    PartlyNegotiable = 1,
    NotNegotiable = 2
}

/// <summary>The contract's main terms, each with a padlock of its own.</summary>
public enum ContractMainTerm
{
    Wage,
    Length,
    LoyaltyBonus,
    AgentFee
}

/// <summary>A term's padlock as the game holds it: where it stands and where it can be set.</summary>
public class ContractLock
{
    public ContractTermLock? Current { get; set; }

    /// <summary>The settings the game offers for it; empty where it didn't say.</summary>
    public List<ContractTermLock> Allowed { get; set; } = [];

    /// <summary>False when the game greys the padlock out.</summary>
    public bool Editable { get; set; } = true;
}

public static class ContractTermLocks
{
    /// <summary>What a lock can be given as.</summary>
    public const string Accepted =
        "negotiable, partlyNegotiable or notNegotiable (the game's \"Kan forhandles\", \"Kan delvis forhandles\", " +
        "\"Kan ikke forhandles\")";

    /// <summary>The game's value for a padlock; null for one outside the three (a bonus's "Fjern og ekskluder").</summary>
    public static ContractTermLock? Of(int? value)
    {
        return value is >= 0 and <= 2 ? (ContractTermLock)value.Value : null;
    }

    /// <summary>A lock by its name, in English or as the game labels it in Norwegian; null for anything else.</summary>
    public static ContractTermLock? Parse(string? text)
    {
        var key = new string((text ?? "").ToLowerInvariant().Where(char.IsLetter).ToArray());

        return key switch
        {
            "negotiable" or "open" or "unlocked" or "kanforhandles" => ContractTermLock.Negotiable,
            "partlynegotiable" or "partly" or "partially" or "partiallynegotiable" or "kandelvisforhandles" =>
                ContractTermLock.PartlyNegotiable,
            "notnegotiable" or "nonnegotiable" or "fixed" or "locked" or "kanikkeforhandles" => ContractTermLock.NotNegotiable,
            _ => null
        };
    }
}
