using System.ComponentModel;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using ModelContextProtocol.Server;

namespace McpServer.Tools;

[McpServerToolType]
public static class ContractsTools
{
    [McpServerTool(Name = "get_contracts", ReadOnly = true, OpenWorld = false)]
    [Description("The contracts of the user's first team in their running Football Manager 27 save, read live from the " +
                 "game. Read only. Returns one entry per player: FM id, name, wage as the game writes it with its " +
                 "period (e.g. \"Kr 1,88mill p/å\"), endDate (yyyy-MM-dd, null without one), timeRemaining as the game " +
                 "writes it, type, agreedPlayingTime (the playing time promised), releaseClause (the minimum fee " +
                 "release clause as written, null when there is none), clausesCount, hasRenewalOffer, and staffAdvice " +
                 "(the staff's advice on renewing). Money is in the screens' currency (NOK here) and texts in the " +
                 "game's display language. Fails with a 503 when the game isn't running or no save is loaded.")]
    public static async Task<string> GetContracts(
        IHttpClientFactory httpFactory,
        [Description("Optional, yyyy-MM-dd: only contracts ending on or before this day, e.g. the season's end. " +
                     "Contracts without an end date are left out.")]
        string? expiringBy = null)
    {
        var http = httpFactory.CreateClient("FootballManagerApi");
        var path = expiringBy is null ? "/api/v1/contracts" : $"/api/v1/contracts?expiringBy={Uri.EscapeDataString(expiringBy)}";
        var response = await http.GetAsync(path);
        return await response.ReadContentOrError();
    }

    [McpServerTool(Name = "get_contract_talks", ReadOnly = true, OpenWorld = false)]
    [Description("A player's contract talks with the user's club in their running Football Manager 27 save, read live " +
                 "on the player without opening the talks. Read only: nothing opens or changes. Works for the club's " +
                 "own players (renewals) and players of other clubs the scouting tools, a squad or search_database " +
                 "listed (FM id). Where no talks are under way the game shows what his agent would open with (a note " +
                 "says so). Returns: playerId, name, stage (Unwilling: he won't talk now, see willingness; Promises: " +
                 "the promises he wants agreed before the contract; Contract: the contract terms), requiresPromises, " +
                 "promisesAgreed, willing, willingness (the game's text on it), promisesAgent and contractAgent (each " +
                 "stage's agent: lines, the talk so far, fromManager marking the manager's own; actions, his buttons: " +
                 "title, enabled, recommended, endsTalks, confirmation; patience 0-100), playingTime (the playing time " +
                 "the promises set), promises (name, value, requiresValue, notes, canBeRemoved, options), " +
                 "promisesCanAdd, terms (wage, length and lengthOptions, loyaltyBonus, agentFee; wageLock, lengthLock, " +
                 "loyaltyBonusLock, agentFeeLock: the padlock on each, Negotiable, PartlyNegotiable or NotNegotiable; " +
                 "addOns: the bonuses and clauses in it with name, value, condition, canBeRemoved, lock; annualValue, " +
                 "wageBudgetImpact, " +
                 "wageRank, yearlyWageRise, remainingWageBudget, averageWageForPlayingTime, keyInformation: the game's " +
                 "summary of the deal; bonusesCanAdd and clausesCanAdd, \"group: entry\" where grouped) and notes. Texts " +
                 "and money as the game shows them. 404 when no list the tools read holds him; 503 when the game isn't " +
                 "running or no save is loaded.")]
    public static async Task<string> GetContractTalks(
        IHttpClientFactory httpFactory,
        [Description("The player's FM id, as get_squad, the scouting tools or search_database list it.")] int playerId)
    {
        var http = httpFactory.CreateClient("FootballManagerApi");
        var response = await http.GetAsync($"/api/v1/contracts/{playerId}/talks");
        return await response.ReadContentOrError();
    }

    [McpServerTool(Name = "press_contract_talks_button", Destructive = true, OpenWorld = false)]
    [Description("Press one of the agent's buttons in a player's contract talks with the user's club in their running " +
                 "Football Manager 27 save, by its label as get_contract_talks lists it at the stage the talks are at " +
                 "(e.g. \"Gjennomfør løfter\" to agree the promises on the table, \"Forhandle om kontrakt\" to go on to " +
                 "the contract, \"Sluttfør avtale\" or \"Foreslå vilkår\" to send the contract on the table). With " +
                 "apply=true the tool opens his talks in the game (starting them where none are under way, as his " +
                 "menu's contract entry does), presses the button and closes the panel again; the talks stay where the " +
                 "press leaves them. A contract-stage button sends the contract on the table, so it's pressed only with " +
                 "expectedWage and expectedLength matching those terms as get_contract_talks shows them. A button " +
                 "that ends the talks (\"Avlys forhandlinger\", endsTalks in get_contract_talks) can't be undone and " +
                 "the game asks to confirm it: the dry run returns that confirmation, and with apply=true and " +
                 "expectedConfirmation set to it the tool answers the game's dialog Yes. Never apply without the user's explicit agreement to this player and these promises or terms, asked " +
                 "for each press. Without apply it's a dry run: the button found and the talks now. Returns playerId, " +
                 "name, button, stage, applied, agentReply (what the agent said after), talks (as get_contract_talks " +
                 "returns them, after the press), confirmation (an ending button's) and notes. 400 with the reason " +
                 "when the button isn't shown, is greyed out, or the terms or confirmation don't match (nothing " +
                 "pressed); 404 when no list the tools read " +
                 "holds him; 503 when the game isn't running." + Guarded)]
    public static async Task<string> PressContractTalksButton(
        IHttpClientFactory httpFactory,
        [Description("The player's FM id, as get_squad, the scouting tools or search_database list it.")] int playerId,
        [Description("The agent's button, as get_contract_talks lists it at the current stage.")] string button,
        [Description("For a contract-stage button: the wage of the terms the user agreed to, exactly as " +
                     "get_contract_talks shows it (e.g. \"Kr 1 350 000 p/å\").")] string? expectedWage = null,
        [Description("For a contract-stage button: the length of the terms the user agreed to, exactly as " +
                     "get_contract_talks shows it (e.g. \"3 år (Sep 2028 - Des 2031)\").")] string? expectedLength = null,
        [Description("For a button that ends the talks: the game's confirmation, exactly as the dry run's " +
                     "confirmation gives it.")] string? expectedConfirmation = null,
        [Description("false (default) for a dry run; true presses the button in the game.")] bool apply = false)
    {
        var http = httpFactory.CreateClient("FootballManagerApi");
        var response = await http.PostAsJsonAsync(
            $"/api/v1/contracts/{playerId}/talks/press?apply={(apply ? "true" : "false")}",
            new { button, expectedWage, expectedLength, expectedConfirmation });
        return await response.ReadContentOrError();
    }

    [McpServerTool(Name = "set_contract_talks_terms", Destructive = false, OpenWorld = false)]
    [Description("Change the contract on the table in a player's contract talks with the user's club in their running " +
                 "Football Manager 27 save, once the talks are under way at the contract stage (get_contract_talks shows " +
                 "stage Contract): the wage (for the period the save shows wages in), the length (one get_contract_talks lists), the loyalty bonus and " +
                 "the agent fee, the padlock on each (wageLock, lengthLock, loyaltyBonusLock, agentFeeLock: how firmly " +
                 "the club holds the term, negotiable, partlyNegotiable or notNegotiable, the game's \"Kan forhandles\", " +
                 "\"Kan delvis forhandles\", \"Kan ikke forhandles\"; the length only negotiable or notNegotiable), and " +
                 "the bonuses and clauses (addOns: added from those get_contract_talks lists as bonusesCanAdd and " +
                 "clausesCanAdd, removed, or their amount, condition or lock changed); terms left out stay " +
                 "as they are. With apply=true the tool changes them in the game as the talks' editors do, without " +
                 "opening the talks. Nothing is sent to his agent: " +
                 "press_contract_talks_button sends the contract (\"Foreslå vilkår\" or \"Sluttfør avtale\") once the " +
                 "user agrees to it. Amounts go the game's own steps (as its + and - buttons, e.g. Kr 5 000 for a wage " +
                 "near Kr 350 000, Kr 250 000 near Kr 5 mill), so one between them ends at the nearest and the change " +
                 "says so; a bonus or clause added starts at the game's own amount unless one is given. Every bonus " +
                 "or clause asked for is found before anything is changed. Never apply without the user's explicit " +
                 "agreement to this player and these terms. Without " +
                 "apply it's a dry run: the changes planned and the talks now. Returns playerId, name, applied, changes " +
                 "(term, before, requested, after, reached, note), talks (as get_contract_talks returns them, after the " +
                 "change) and notes; a bonus or clause's term is its label. 400 with the reason when the talks aren't " +
                 "under way at the contract stage, no term is given, the length isn't offered, or a bonus or clause " +
                 "can't be found, added, removed or given that condition (nothing changed); 404 when no list the tools " +
                 "read holds him; " +
                 "503 when the game isn't running." + Guarded)]
    public static async Task<string> SetContractTalksTerms(
        IHttpClientFactory httpFactory,
        [Description("The player's FM id, as get_squad, the scouting tools or search_database list it.")] int playerId,
        [Description("The wage in the save's currency and for the period its wages show, as get_contract_talks shows " +
                     "it, as a whole number (e.g. 340000 for \"Kr 340 000 p/å\", a year; 6500 for \"£6,500 p/w\", a week).")]
        long? wage = null,
        [Description("One of the lengths get_contract_talks lists, whole or by its start (e.g. \"3 år\").")]
        string? length = null,
        [Description("The loyalty bonus in the save's currency, as a whole number.")] long? loyaltyBonus = null,
        [Description("The agent fee in the save's currency, as a whole number.")] long? agentFee = null,
        [Description("The padlock on the wage: negotiable, partlyNegotiable or notNegotiable.")] string? wageLock = null,
        [Description("The padlock on the length: negotiable or notNegotiable.")] string? lengthLock = null,
        [Description("The padlock on the loyalty bonus: negotiable, partlyNegotiable or notNegotiable.")]
        string? loyaltyBonusLock = null,
        [Description("The padlock on the agent fee: negotiable, partlyNegotiable or notNegotiable.")] string? agentFeeLock = null,
        [Description("Bonuses and clauses to add, remove or change, done in this order, e.g. " +
                     "[{\"name\": \"Assistbonus\", \"action\": \"add\", \"amount\": 20000}, " +
                     "{\"name\": \"Rent bur-bonus\", \"action\": \"remove\"}, " +
                     "{\"name\": \"Årlig lønnsøkning\", \"condition\": \"15 %\"}, " +
                     "{\"name\": \"Kampbonus\", \"lock\": \"notNegotiable\"}].")]
        List<ContractAddOnChange>? addOns = null,
        [Description("false (default) for a dry run; true changes the terms in the game.")] bool apply = false)
    {
        var http = httpFactory.CreateClient("FootballManagerApi");
        var response = await http.PostAsJsonAsync(
            $"/api/v1/contracts/{playerId}/talks/terms?apply={(apply ? "true" : "false")}",
            new { wage, length, loyaltyBonus, agentFee, wageLock, lengthLock, loyaltyBonusLock, agentFeeLock, addOns });
        return await response.ReadContentOrError();
    }

    /// <summary>One bonus or clause to add to the contract on the table, remove from it, or change in it.</summary>
    public sealed class ContractAddOnChange
    {
        [Description("As get_contract_talks shows it: one in the contract's addOns (\"Kampbonus\"; with its condition " +
                     "where two share a name, \"Lønn etter antall ligakamper: 10 kamper\") or one it lists to add " +
                     "(\"Assistbonus\", \"Målbonus på sesongbasis: 5 mål\").")]
        [JsonPropertyName("name")]
        public required string Name { get; set; }

        [Description("add, remove or change (the default).")]
        [JsonPropertyName("action")]
        public string? Action { get; set; }

        [Description("Its amount in the save's currency, as a whole number; the game's own steps apply.")]
        [JsonPropertyName("amount")]
        public long? Amount { get; set; }

        [Description("Its condition, one the game offers for it (e.g. \"15 %\" for a yearly wage rise; a group's entry " +
                     "to add can also be named by the group with the entry as condition).")]
        [JsonPropertyName("condition")]
        public string? Condition { get; set; }

        [Description("Its padlock: negotiable, partlyNegotiable or notNegotiable.")]
        [JsonPropertyName("lock")]
        public string? Lock { get; set; }
    }

    // What an apply returns, the same for the three contract tools.
    private const string Outcome =
        "applied is No (dry run), Yes, or Partial: the entry was picked (or may have been) but the game's dialog wasn't " +
        "answered, so the game may be waiting on the user; menu (NotWritten, Written, Unknown), dialog (NotShown, " +
        "NotAnswered, Answered, Unknown) and notes say what to resolve. Never send it again after Partial: ask the user to " +
        "check the game. confirmed says whether the read back shows exactly what was asked (null when it can't tell).";

    // Writes go only to the test save, or to the real save once its game version is released for writes (SaveGuard);
    // the real save is copied to the backup folder before each one.
    private const string Guarded =
        " Writes are refused (400, nothing sent) unless the open save is the test save, or the configured real save on a " +
        "game version cleared for writes; the real save is copied first.";

    [McpServerTool(Name = "release_player", Destructive = true, OpenWorld = false)]
    [Description("Let one of the user's own players go, through his menu in the running game. how: \"Free\" releases " +
                 "him on a free transfer at once (the club pays off what's left of his contract), \"Mutual\" offers to " +
                 "end his contract by mutual consent (he accepts or refuses), \"EndOfContract\" marks him to leave when " +
                 "his contract ends. Player by FM id from get_squad or get_contracts. By default a dry run: it reads " +
                 "his menu and returns the entry it would pick and the game's confirmation in the game's language (for " +
                 "a release, its cost in NOK), writing nothing. Only how=Free can be applied so far (Mutual and " +
                 "EndOfContract are refused with 400, nothing sent: let the user do those in the game). A release CAN'T " +
                 "BE UNDONE: show the user the player, how and the cost, and apply only once the user has explicitly " +
                 "agreed, with apply=true AND confirmRelease=true AND expectedConfirmation set to the dry run's " +
                 "confirmation, unchanged. Applying refuses (400, nothing sent) when the game's menu now shows another " +
                 "confirmation or none, or while a dialog is open. It checks the menu entry again and sends it as the " +
                 "game does once its own confirmation is answered \"Yes\" (so no dialog shows). " + Outcome + " The game " +
                 "decides a release at its next day's processing, so right after it he is still in the squad " +
                 "(stillInSquad true, confirmed null): never send it again. The board can block letting a valued player " +
                 "go (the inbox then says the board blocked it and he stays); after continuing, check get_inbox and " +
                 "get_squad. boardBlock: the board's earlier refusal to let him go, from the inbox (date and text; null " +
                 "when there is none). When set, a new release will likely be blocked again: show the user before " +
                 "asking to send it. Fails with a clear error when the game's menu doesn't offer that for him now. Refused while " +
                 "a match is being played." + Guarded)]
    public static async Task<string> ReleasePlayer(
        IHttpClientFactory httpFactory,
        [Description("The player's FM id.")] int playerId,
        [Description("Free, Mutual or EndOfContract.")] string how,
        [Description("False (the default) only checks. True lets him go: only once the user has agreed.")] bool apply = false,
        [Description("Needed with apply=true: true once the user has explicitly agreed to let him go at the dry run's terms.")]
        bool confirmRelease = false,
        [Description("Needed with apply=true: the dry run's confirmation (its cost), exactly as it returned it and the user agreed to.")]
        string? expectedConfirmation = null)
    {
        var http = httpFactory.CreateClient("FootballManagerApi");
        var response = await http.PostAsJsonAsync(
            $"/api/v1/contracts/release?apply={apply.ToString().ToLowerInvariant()}&confirmRelease={confirmRelease.ToString().ToLowerInvariant()}",
            new { playerId, how, expectedConfirmation });
        return await response.ReadContentOrError();
    }

    [McpServerTool(Name = "set_squad_status", OpenWorld = false)]
    [Description("Change the squad status (the playing time his contract promises, get_contracts' agreedPlayingTime) of " +
                 "one of the user's own players, through his menu in the running game. status is the status as the " +
                 "game's menu labels it, in the game's language (Norwegian here, e.g. \"Stallspiller\" or \"Fast " +
                 "spiller\"); case and accents on a, e, o don't matter, but write ø and æ as they are. By default a dry " +
                 "run: it returns his current status, every status the menu offers him (choices; his own is greyed out) " +
                 "and the game's confirmation, writing nothing. Lowering a promised status can upset him: show the user " +
                 "first. Apply with apply=true: it sends the status as the game does once its own confirmation is answered " +
                 "\"Yes\" (the user agreeing to the dry run's confirmation is that answer; no dialog shows); " +
                 "agreedPlayingTimeAfter is read back from his contract. " + Outcome + " Fails with the menu's statuses " +
                 "when none matches, and when he already has that status. Refused while a match is being played." + Guarded)]
    public static async Task<string> SetSquadStatus(
        IHttpClientFactory httpFactory,
        [Description("The player's FM id.")] int playerId,
        [Description("The new status, as the game's menu labels it.")] string status,
        [Description("False (the default) only checks. True changes it: only once the user has agreed.")] bool apply = false)
    {
        var http = httpFactory.CreateClient("FootballManagerApi");
        var response = await http.PostAsJsonAsync($"/api/v1/contracts/squad-status?apply={apply.ToString().ToLowerInvariant()}", new { playerId, status });
        return await response.ReadContentOrError();
    }

    [McpServerTool(Name = "hand_renewal_to_dof", OpenWorld = false)]
    [Description("Hand the renewal of one of the user's own players' contracts to the director of football, through his " +
                 "menu in the running game: the DoF then negotiates it. By default a dry run: it returns the menu entry " +
                 "it would pick and the game's confirmation, writing nothing. Apply with apply=true once the user agrees: " +
                 "it sends the entry as the game does once its own confirmation is answered \"Yes\" (no dialog " +
                 "shows); the director of football reports on the talks in the inbox later. " + Outcome + " Fails with a " +
                 "clear error when the game's menu doesn't offer it for him now (e.g. already handed over). Refused " +
                 "while a match is being played." + Guarded)]
    public static async Task<string> HandRenewalToDof(
        IHttpClientFactory httpFactory,
        [Description("The player's FM id.")] int playerId,
        [Description("False (the default) only checks. True hands it over: only once the user has agreed.")] bool apply = false)
    {
        var http = httpFactory.CreateClient("FootballManagerApi");
        var response = await http.PostAsJsonAsync($"/api/v1/contracts/dof-renewal?apply={apply.ToString().ToLowerInvariant()}", new { playerId });
        return await response.ReadContentOrError();
    }
}
