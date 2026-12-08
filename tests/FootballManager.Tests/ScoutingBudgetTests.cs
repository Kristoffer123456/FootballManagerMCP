using FootballManager.Api.Responses.Scouting;
using FootballManager.Domain.Scouting;

namespace FootballManager.Tests;

// The scouting screen's budget ("Kr 34 000") isn't a season total: the season's costs ("Kr 2,94mill") are far above
// it. Nothing is worked out from the two, which gave a budget 8613% spent.
public class ScoutingBudgetTests
{
    [Fact]
    public void The_budget_is_given_as_read_with_nothing_worked_out_from_the_spending()
    {
        var names = typeof(ScoutingBudgetResponse).GetProperties().Select(property => property.Name).ToList();

        Assert.Equal(["Currency", "Budget", "SpentThisSeason", "SpentThisMonth"], names);
        Assert.DoesNotContain("Remaining", typeof(ScoutingBudget).GetProperties().Select(property => property.Name));
    }
}
