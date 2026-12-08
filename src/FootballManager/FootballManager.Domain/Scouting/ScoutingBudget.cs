namespace FootballManager.Domain.Scouting;

/// <summary>
/// The club's scouting budget and what scouting has cost so far, in pounds sterling: the unit the game keeps money in,
/// whatever currency its screens show. The budget is the figure the scouting screen shows as its budget ("Kr 34 000"
/// for 2686); it isn't a season's total, which the season's costs far exceed, so nothing is worked out from the two. Scouting has no price up front: an assignment costs travel,
/// accommodation and expenses as the scout works, more for each match he watches.
/// </summary>
public class ScoutingBudget
{
    public const string Currency = "GBP";

    public long? Budget { get; set; }
    public long? SpentThisSeason { get; set; }
    public long? SpentThisMonth { get; set; }
}
