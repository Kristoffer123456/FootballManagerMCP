using FootballManager.Domain.Players;

namespace FootballManager.Tests;

// The asking price is a number in the game's own unit (pounds), next to a value the game writes in the screens'
// currency ("Kr 40mill"): the currency has to go with it, or the two read as the same money.
public class AskingPriceCurrencyTests
{
    [Fact]
    public void An_asking_price_names_its_currency()
    {
        Assert.Equal("GBP", new PlayerContract { AskingPrice = 1589360 }.AskingPriceCurrency);
    }

    [Fact]
    public void No_asking_price_names_no_currency()
    {
        Assert.Null(new PlayerContract().AskingPriceCurrency);
    }
}
