namespace FootballManager.Api.Responses.Scouting;

/// <summary>
/// The scouting budget and spending, in pounds sterling: the unit the game keeps money in, whatever currency its screens
/// show. Budget is the figure the scouting screen shows as its budget; it isn't the season's total, so compare it with
/// the spending only as the screen does, side by side.
/// </summary>
public class ScoutingBudgetResponse
{
    public required string Currency { get; set; }
    public long? Budget { get; set; }
    public long? SpentThisSeason { get; set; }
    public long? SpentThisMonth { get; set; }
}
