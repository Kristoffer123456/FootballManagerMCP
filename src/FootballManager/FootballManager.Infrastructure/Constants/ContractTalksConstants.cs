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

    public static readonly string[] ContractProperties =
    [
        SpeakTo, Patience, PromisesAgreed, Wage, Length, LengthComponent, LoyaltyBonus, AgentFee, AnnualValue, WageBudgetImpact,
        WageRank, YearlyWageRise, RemainingWageBudget, AverageWageForPlayingTime, KeyInformation, BonusesCanAdd, ClausesCanAdd
    ];

    public const string AddOnName = "Name";
    public const string AddOnCash = "AddOnCashValue";
    public const string AddOnNumber = "AddOnNumericValue";
    public const string AddOnCanBeRemoved = "AddOnCanBeRemoved";

    public static readonly string[] AddOnProperties = [AddOnName, AddOnCash, AddOnNumber, AddOnCanBeRemoved];

    // The talks in the game: the panel the menu's contract entry ("Innled kontraktsforhandlinger") opens with its news
    // action 7, the agent's buttons (SIButton#StandardButton, labelled by an SIText within) in its SpeakTo container.
    // Opened through /newsaction on 09/12/2026 for Sævar Atli Magnússon: "Sluttfør avtale" and "Avlys forhandlinger"
    // showed there, as his record's SpeakTo lists them.
    public const string PanelName = "ContractNegotiationTool";
    public const string Panel = "Panel#" + PanelName;
    public const int PanelNewsAction = 7;
    public const string AgentContainer = "TemplateContainer#SpeakToContainer";
    public const string ClosePanelEndpoint = "/closepanel";
}
