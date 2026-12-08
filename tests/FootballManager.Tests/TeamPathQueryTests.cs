using FootballManager.Infrastructure.Clients;
using FootballManager.Infrastructure.Constants;

namespace FootballManager.Tests;

// A team found in a cup or European competition is reached through the user's fixture list, which the game only
// answers when the query sizes it: reads from such a team must pass the fixture window, as the team's season does.
public class TeamPathQueryTests
{
    [Fact]
    public void A_team_reached_through_the_fixture_list_is_read_with_the_fixture_window()
    {
        var query = TeamsBridgeClient.From(
            GameConstants.HumanRoot, "Club.MainTeam.FixtureList[17].Competition.TeamList[146]").ToString();

        Assert.Contains("ctx=PreviousAmount%3A", query);
        Assert.Contains("ctx=FutureAmount%3A", query);
    }

    [Fact]
    public void A_league_team_is_read_without_the_fixture_window()
    {
        var query = TeamsBridgeClient.From(GameConstants.HumanRoot, "Club.MainTeam.Division.TeamList[3]").ToString();

        Assert.DoesNotContain("PreviousAmount", query);
    }
}
