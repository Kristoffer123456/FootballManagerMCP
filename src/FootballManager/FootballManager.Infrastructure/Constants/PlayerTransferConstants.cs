namespace FootballManager.Infrastructure.Constants;

// A player's transfer state, as his record (Person) binds it with the user's manager and team as contexts. Read on
// 08/12/2026 (game date 5.9.2028) on Espen Aalberg of KFUM Oslo, after Brann's accepted bid had come to nothing:
// ContractClub.Name "KFUM Oslo", the status text "Ikke valgt", ActiveTransferOffersCount 0, RecentOfferType "Overgang",
// CanHumanMakeTransferOffer true, CanBeOfferedContract false, RequiresPreContractPromisesNegotiations true, and one
// interest row: Brann, "Aktiv interesse", the other fields "-".
internal static class PlayerTransferConstants
{
    public const string Club = "ContractClub.Name";
    public const string ClubTransferStatus = "TransferStatusDetails.TransferStatusDescription.Text";
    public const string Wage = "FullContract.Wage.DisplayValue";
    public const string ValueRange = "TransferValueRange.TransferValueRangeString";
    public const string ActiveOffers = "ActiveTransferOffersCount";
    public const string RecentOfferType = "RecentOfferType";
    public const string CanMakeOffer = "CanHumanMakeTransferOffer";
    public const string CanBeOfferedContract = "CanBeOfferedContract";
    public const string RequiresPromises = "RequiresPreContractPromisesNegotiations";

    public static readonly string[] Properties =
    [
        GameConstants.UniqueId, GameConstants.Name, Club, ClubTransferStatus, Wage, ValueRange, ActiveOffers, RecentOfferType,
        CanMakeOffer, CanBeOfferedContract, RequiresPromises
    ];

    // The clubs after him: those with an offer, those with interest.
    public const string Interest = "ActiveTransferOffersAndAllInterestsList";

    public const string InterestClub = "Club.Name";
    public const string InterestType = "TransferInterestTypeString";
    public const string InterestOfferType = "TransferOfferType";
    public const string InterestDate = "Date";
    public const string InterestCost = "TotalTransferCost";

    public static readonly string[] InterestProperties = [InterestClub, InterestType, InterestOfferType, InterestDate, InterestCost];
}
