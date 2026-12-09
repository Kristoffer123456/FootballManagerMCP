using FootballManager.Domain.Contracts;

namespace FootballManager.Infrastructure.Constants;

// A player's contract talks with the user's club, as his record (Person) holds them in two edit sessions the game builds
// for the club passed as "BuyingClub" (the user's), with the user's manager and team as contexts. Both answer whether
// talks are under way or not, and without the panel open. Read on 09/12/2026 (game date 5.9.2028) on Brann's own players:
// Sævar Atli Magnússon, promises agreed (the contract session's HasPreContractPromises true) and the contract stage
// under way: Wage "Kr 1 350 000 p/å", EndDate "3 år (Sep 2028 - Des 2031)", agent buttons "Avlys forhandlinger" and
// "Sluttfør avtale"; Simen Vidtun Nilsen, promises suggested: the manager's line "Forhandle om kontrakt" in the promises
// session's talk; Neraysho Kasanwirjo, unwilling: the promises session's IsWillingToEnterNegotiations false, with
// "... ikke interessert i kontraktssamtaler" (the contract session says true for every player).
internal static class ContractTalksConstants
{
    public const string BuyingClub = "BuyingClub";
    public const string BuyingClubPath = "Human/Club";

    public const string RequiresPromises = "RequiresPreContractPromisesNegotiations";

    public static readonly string[] PlayerProperties = [GameConstants.UniqueId, GameConstants.Name, RequiresPromises];

    // Both sessions.
    public const string SpeakTo = "SpeakTo.Actions";
    public const string Patience = "NegotiationPatience";

    // The promises the player wants before the contract.
    public const string PromisesSession = "PreContractPromisesEditSession";
    public const string Willing = "IsWillingToEnterNegotiations";
    public const string Willingness = "UnwillingToEnterNegotiationsDescription";
    public const string PlayingTime = "AgreedPlayingTime";
    public const string PromisesCanAdd = "PossiblePlayingTimesAndPromises";
    public const string Promises = "PromisesList";

    public static readonly string[] PromisesProperties = [SpeakTo, Patience, Willing, Willingness, PlayingTime, PromisesCanAdd];

    public const string PromiseName = "Name";
    public const string PromiseValue = "PromiseLinkedValue";
    public const string PromiseOptions = "PromisePossibleLinkedValues";
    public const string PromiseRequiresValue = "PromiseRequiresLinkedValue";
    public const string PromiseNotes = "PromiseAdditionalNotes";
    public const string PromiseCanBeRemoved = "PromiseCanBeRemoved";

    public static readonly string[] PromiseProperties =
        [PromiseName, PromiseValue, PromiseOptions, PromiseRequiresValue, PromiseNotes, PromiseCanBeRemoved];

    // The contract.
    public const string ContractSession = "ContractEditSession";
    public const string PromisesAgreed = "HasPreContractPromises";
    public const string Wage = "Wage";
    public const string Length = "EndDate";
    public const string LengthComponent = "EndDateComponentInfo";
    public const string LoyaltyBonus = "LoyaltyBonus";
    public const string AgentFee = "AgentFee";
    public const string AnnualValue = "ContractNegotiationOfferAnnualValue";
    public const string WageBudgetImpact = "ContractNegotiationWageBudgetImpactSummary";
    public const string WageRank = "ContractNegotiationOfferedWageRank";
    public const string YearlyWageRise = "ContractNegotiationYearlyWageRise";
    public const string RemainingWageBudget = "ContractNegotiationRemainingWageBudget";
    public const string AverageWageForPlayingTime = "ContractNegotiationAverageWageForPlayingTime";
    public const string KeyInformation = "ContractNegotiationKeyInformation";
    public const string BonusesCanAdd = "BonusesCanAdd";
    public const string ClausesCanAdd = "ClausesCanAdd";
    public const string AddOns = "AddOnList";

    // The padlocks: each term's dropdown of how firmly the club holds it, written as its value (0 "Kan forhandles", 1
    // "Kan delvis forhandles", 2 "Kan ikke forhandles"; a bonus's or clause's 3 "Fjern og ekskluder" removes it), with
    // the values it offers in its editor's BaseComponentData.PossibleLockStatuses (the length's only 0 and 2). Tried on
    // 09/12/2026 on the test save with Sævar Atli Magnússon at the contract stage: /set of WeeklyWageLockStatus and of a
    // bonus's AddOnLockStatus took and held when read again, its padlock in the open panel turning from neutral to
    // negative (1) and very negative (2); 3 removed the bonus.
    public const string WageLock = "WeeklyWageLockStatus";
    public const string LengthLock = "EndDateLockStatus";
    public const string LoyaltyBonusLock = "LoyaltyBonusLockStatus";
    public const string AgentFeeLock = "AgentFeeLockStatus";
    public const string AddOnLock = "AddOnLockStatus";

    public static readonly string[] ContractProperties =
    [
        SpeakTo, Patience, PromisesAgreed, Wage, Length, LengthComponent, LoyaltyBonus, AgentFee, AnnualValue, WageBudgetImpact,
        WageRank, YearlyWageRise, RemainingWageBudget, AverageWageForPlayingTime, KeyInformation, BonusesCanAdd, ClausesCanAdd,
        WageLock, LengthLock, LoyaltyBonusLock, AgentFeeLock
    ];

    public const string AddOnName = "Name";
    public const string AddOnCash = "AddOnCashValue";
    public const string AddOnNumber = "AddOnNumericValue";
    public const string AddOnCanBeRemoved = "AddOnCanBeRemoved";

    public static readonly string[] AddOnProperties = [AddOnName, AddOnCash, AddOnNumber, AddOnCanBeRemoved, AddOnLock];

    // The talks in the game: the panel the menu's contract entry ("Innled kontraktsforhandlinger") opens with its news
    // action 7, the agent's buttons (SIButton#StandardButton, labelled by an SIText within) in its SpeakTo container.
    // Opened through /newsaction on 09/12/2026 for Sævar Atli Magnússon: "Sluttfør avtale" and "Avlys forhandlinger"
    // showed there, as his record's SpeakTo lists them.
    public const string PanelName = "ContractNegotiationTool";
    public const string Panel = "Panel#" + PanelName;
    public const int PanelNewsAction = 7;
    public const string AgentContainer = "TemplateContainer#SpeakToContainer";
    public const string ClosePanelEndpoint = "/closepanel";

    // Changing the contract on the table, as the talks' editors do, without the panel open. Each money term has an editor
    // (its component) with an id its + and - carry, presets in the game's own unit (a wage's is per week), and the amount
    // in the user's currency (ForeignValue). Tried on 09/12/2026 on the test save with Torjus Østervold Mellingen, talks
    // at the contract stage: /set of Wage to a preset ("Kr 370 000 p/å") and of EndDate to an offered length took, and
    // held when read again; + (EventFmxIncrementCashValue, Data 8) raised the wage from Kr 370 000 to Kr 375 000 with the
    // panel open, as recorded from its button, and the same event sent without the panel did too (steps of Kr 5 000
    // there, Kr 250 000 near Kr 5 mill; the loyalty bonus Kr 2 500, the agent fee Kr 250). A whole number written to Wage
    // set it to Kr 0: it takes only the game's own value pair, so amounts between presets are reached by steps.
    public const string SetEndpoint = "/set";
    public const string NativeEndpoint = "/native";
    public const string RaiseEvent = "EventFmxIncrementCashValue";
    public const string LowerEvent = "EventFmxDecrementCashValue";

    public const string CashIdentifier = "CashSelectionIdentifier";
    public const string CashSteps = "CashSelectionIntervalsInfo";
    public const string CashPresets = CashSteps + ".IntervalValues";
    public const string ComponentState = "BaseComponentData";
    public const string ComponentHidden = "IsHidden";
    public const string LengthOptions = LengthComponent + ".PossibleValues";

    // Bonuses and clauses, as the talks' editors change them. Each in the session's AddOnList is its own editor: its
    // + and - and bin button send EventFmxIncrementCashValue, EventFmxDecrementCashValue and EventFmxRemoveAddOn with it
    // as the target and no data; its amount takes a preset of its own (AddOnPossibleCashValues), its condition one of
    // its offered values (AddOnPossibleNumericValues). Picking one in "Legg til bonus" or "Legg til klausul" sends
    // EventFmxAddContractBonus or EventFmxAddContractClause to the session with the dropdown's row (its RowData, label
    // and value; the value alone added a release clause instead). Tried on 09/12/2026 on the test save with Torjus
    // Østervold Mellingen without the panel open: Kampbonus removed and added again, its amount set to a preset and
    // stepped down, "Lønn etter antall ligakamper: 15 kamper" added and removed, "Årlig lønnsøkning" set from 10 % to 15 %;
    // each held when read again.
    public const string AddOnPossibleCash = "AddOnPossibleCashValues";
    public const string AddOnPossibleNumbers = "AddOnPossibleNumericValues";
    public const string AddOnCashPresets = AddOnPossibleCash + ".IntervalValues";
    public const string RemoveAddOnEvent = "EventFmxRemoveAddOn";
    public const string AddBonusEvent = "EventFmxAddContractBonus";
    public const string AddClauseEvent = "EventFmxAddContractClause";
    public const string NoData = "null";

    public static readonly string[] AddOnEditorProperties =
        [AddOnName, AddOnCash, AddOnNumber, AddOnCanBeRemoved, AddOnPossibleCash, AddOnPossibleNumbers, ComponentState, AddOnLock];

    public static readonly string[] AddOnOfferProperties = [BonusesCanAdd, ClausesCanAdd];

    /// <summary>The session's padlock for a main term, and the term's editor.</summary>
    public static (string Property, string Component) LockOf(ContractMainTerm term)
    {
        return term switch
        {
            ContractMainTerm.Wage => (WageLock, "WeeklyWageComponentInfo"),
            ContractMainTerm.Length => (LengthLock, LengthComponent),
            ContractMainTerm.LoyaltyBonus => (LoyaltyBonusLock, "LoyaltyBonusComponentInfo"),
            _ => (AgentFeeLock, "AgentFeeComponentInfo")
        };
    }

    /// <summary>The session's property for a money term, and its editor.</summary>
    public static (string Property, string Component) CashTermOf(ContractCashTermKind kind)
    {
        return kind switch
        {
            ContractCashTermKind.Wage => (Wage, "WeeklyWageComponentInfo"),
            ContractCashTermKind.LoyaltyBonus => (LoyaltyBonus, "LoyaltyBonusComponentInfo"),
            ContractCashTermKind.AgentFee => (AgentFee, "AgentFeeComponentInfo"),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "A bonus's or clause's amount is in its own editor.")
        };
    }
}
