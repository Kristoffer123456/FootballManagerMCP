using FootballManager.Domain.Scouting;
using FootballManager.Infrastructure.Constants;

namespace FootballManager.Tests;

// A menu action without its own game id must never fall back to another action's: the write would pick the wrong menu.
public class MenuActionIdTests
{
    [Fact]
    public void Every_menu_action_has_its_own_game_id()
    {
        var ids = Enum.GetValues<PlayerMenuAction>().Select(ScoutingConstants.ActionIdOf).ToList();

        Assert.Equal(ids.Count, ids.Distinct().Count());
    }

    [Fact]
    public void An_action_the_client_doesnt_know_throws_rather_than_picking_another()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ScoutingConstants.ActionIdOf((PlayerMenuAction)999));
    }
}
