using FootballManager.Domain.Contracts;

namespace FootballManager.Tests;

public class ContractTermLocksTests
{
    [Theory]
    [InlineData("negotiable", ContractTermLock.Negotiable)]
    [InlineData("Kan forhandles", ContractTermLock.Negotiable)]
    [InlineData("partlyNegotiable", ContractTermLock.PartlyNegotiable)]
    [InlineData("partly negotiable", ContractTermLock.PartlyNegotiable)]
    [InlineData("Kan delvis forhandles", ContractTermLock.PartlyNegotiable)]
    [InlineData("notNegotiable", ContractTermLock.NotNegotiable)]
    [InlineData("non-negotiable", ContractTermLock.NotNegotiable)]
    [InlineData("Kan ikke forhandles", ContractTermLock.NotNegotiable)]
    public void A_lock_is_read_in_english_or_as_the_game_labels_it(string given, ContractTermLock expected)
    {
        Assert.Equal(expected, ContractTermLocks.Parse(given));
    }

    [Theory]
    [InlineData("")]
    [InlineData("maybe")]
    [InlineData("Fjern og ekskluder")]
    public void Anything_else_is_no_lock(string given)
    {
        Assert.Null(ContractTermLocks.Parse(given));
    }

    [Fact]
    public void The_games_remove_row_is_no_lock()
    {
        Assert.Equal((ContractTermLock?)ContractTermLock.PartlyNegotiable, ContractTermLocks.Of(1));
        Assert.Null(ContractTermLocks.Of(3));
    }
}
