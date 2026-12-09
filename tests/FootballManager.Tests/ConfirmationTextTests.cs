using FootballManager.Domain.Scouting;

namespace FootballManager.Tests;

public class ConfirmationTextTests
{
    private const string End =
        "Er du sikker på at du ønsker å avlyse forhandlingene? Avtalen vil bli kansellert og du kan ikke gjenoppta samtalene umiddelbart.";

    [Fact]
    public void A_dialog_holding_the_whole_confirmation_holds_it()
    {
        Assert.True(ConfirmationText.IsHeldBy("Avlys forhandlinger: " + End, End));
    }

    [Fact]
    public void A_dialog_cut_where_the_ui_tree_cuts_it_holds_the_confirmation_it_starts()
    {
        // As the plugin's /ui listed the dialog on 09/12/2026.
        Assert.True(ConfirmationText.IsHeldBy(
            "Avlys forhandlinger: Er du sikker på at du ønsker å avlyse forhandlingene? Avtalen vil bli kansellert…", End));
    }

    [Theory]
    [InlineData("Avlys forhandlinger: Er du sikker på at du ønsker å selge spilleren? Avtalen vil bli kansellert…")]
    [InlineData("Avlys forhandlinger: Er du sikker…")]
    [InlineData("Avlys forhandlinger: Er du sikker på at du ønsker å avlyse forhandlingene? Avtalen vil bli kansellert")]
    public void A_dialog_that_doesnt_show_enough_of_it_or_says_otherwise_doesnt_hold_it(string dialog)
    {
        Assert.False(ConfirmationText.IsHeldBy(dialog, End));
    }

    [Fact]
    public void An_empty_confirmation_is_held_by_no_dialog()
    {
        Assert.False(ConfirmationText.IsHeldBy("Avlys forhandlinger: Er du sikker…", " "));
    }
}
