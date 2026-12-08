using FootballManager.Application.Exceptions;
using FluentResults;
using FootballManager.Application.Interfaces;
using FootballManager.Application.ResultErrors;
using FootballManager.Application.Services;
using FootballManager.Domain.Saves;
using FootballManager.Domain.Transfers;
using NSubstitute;

namespace FootballManager.Tests;

public class TransferOfferTests
{
    private const int Borges = 51;
    private const long Step = 10_000;

    private readonly ITransferGameClient _game = Substitute.For<ITransferGameClient>();
    private readonly ISaveGuard _saveGuard = Substitute.For<ISaveGuard>();
    private readonly TransferService _transfers;

    // The fee the panel's field holds; each press of a button moves it a step.
    private long _fee = 680_000;
    private string _panelPlayer = "(Daniel Borges)";
    private bool _canSuggest = true;
    private bool _agreed;

    public TransferOfferTests()
    {
        _transfers = new TransferService(_game, _saveGuard);
        _game.ReadOfferPanelAsync(Arg.Any<CancellationToken>()).Returns((OfferPanel?)null);
        _game.FindPlayerAsync(Borges, Arg.Any<CancellationToken>())
            .Returns(new TransferTarget { Id = Borges, Name = "Daniel Borges", Club = "Mirassol", CanMakeOffer = true });
        _saveGuard.PrepareWriteAsync(Arg.Any<CancellationToken>())
            .Returns(Result.Ok(new SaveClearance { SaveName = "MCPFM investigation", IsTestSave = true }));
        _game.OpenOfferPanelAsync(Borges, Arg.Any<CancellationToken>()).Returns(_ => Panel());
        _game.StepFeeAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            _fee += call.Arg<bool>() ? Step : -Step;
            return Panel();
        });
        _game.SendOfferAsync(Arg.Any<CancellationToken>()).Returns(_ => Panel("Proposta atual"));
    }

    [Fact]
    public async Task The_dry_run_shows_the_player_his_club_and_the_fee_and_opens_nothing()
    {
        var offer = (await _transfers.MakeOfferAsync(Borges, OfferTerms.Fee, 790_000, null, apply: false)).Value;

        Assert.False(offer.Applied);
        Assert.Equal("Daniel Borges", offer.PlayerName);
        Assert.Equal("Mirassol", offer.Club);
        Assert.Equal(790_000, offer.Fee);
        Assert.False(offer.Sent);
        await _game.DidNotReceiveWithAnyArgs().OpenOfferPanelAsync(default);
        await _game.DidNotReceiveWithAnyArgs().SendOfferAsync();
        await _saveGuard.DidNotReceiveWithAnyArgs().PrepareWriteAsync(default);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10_000)]
    public async Task A_fee_that_is_not_positive_is_refused(long fee)
    {
        var result = await _transfers.MakeOfferAsync(Borges, OfferTerms.Fee, fee, null, apply: true);

        Assert.Contains("fee", Messages(result));
        await _game.DidNotReceiveWithAnyArgs().OpenOfferPanelAsync(default);
    }

    [Fact]
    public async Task A_player_no_list_holds_is_not_found()
    {
        var result = await _transfers.MakeOfferAsync(99, OfferTerms.Fee, 790_000, null, apply: false);

        Assert.True(result.HasError<EntityDoesNotExistError>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_player_whose_menu_offers_no_transfer_offer_is_refused_and_nothing_opens(bool apply)
    {
        _game.FindPlayerAsync(Borges, Arg.Any<CancellationToken>())
            .Returns(new TransferTarget { Id = Borges, Name = "Daniel Borges", Club = "Santos", CanMakeOffer = false });

        var result = await _transfers.MakeOfferAsync(Borges, OfferTerms.Fee, 790_000, null, apply);

        Assert.Contains("doesn't offer", Messages(result));
        await _game.DidNotReceiveWithAnyArgs().OpenOfferPanelAsync(default);
        await _saveGuard.DidNotReceiveWithAnyArgs().PrepareWriteAsync(default);
    }

    [Fact]
    public async Task An_apply_the_save_guard_refuses_opens_nothing()
    {
        _saveGuard.PrepareWriteAsync(Arg.Any<CancellationToken>())
            .Returns(Result.Fail<SaveClearance>(new SaveRefusedError("Another save is loaded.")));

        var result = await _transfers.MakeOfferAsync(Borges, OfferTerms.Fee, 790_000, null, apply: true);

        Assert.Contains("Another save is loaded.", Messages(result));
        await _game.DidNotReceiveWithAnyArgs().OpenOfferPanelAsync(default);
    }

    [Fact]
    public async Task Applying_raises_the_fee_to_the_one_asked_and_sends_it()
    {
        var offer = (await _transfers.MakeOfferAsync(Borges, OfferTerms.Fee, 790_000, null, apply: true)).Value;

        Assert.True(offer.Sent);
        Assert.Equal(680_000, offer.StartingFee);
        Assert.Equal(["Meu ponto de partida seria R$2.05 MI à vista."], offer.Advice);
        Assert.Equal(["Proposta atual"], offer.Response);
        await _game.Received(11).StepFeeAsync(true, Arg.Any<CancellationToken>());
        await _game.Received(1).SendOfferAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Applying_lowers_the_fee_when_the_panel_starts_above_it()
    {
        var offer = (await _transfers.MakeOfferAsync(Borges, OfferTerms.Fee, 650_000, null, apply: true)).Value;

        Assert.True(offer.Sent);
        await _game.Received(3).StepFeeAsync(false, Arg.Any<CancellationToken>());
        await _game.DidNotReceive().StepFeeAsync(true, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_fee_the_buttons_cannot_reach_exactly_is_not_sent()
    {
        var result = await _transfers.MakeOfferAsync(Borges, OfferTerms.Fee, 795_000, null, apply: true);

        Assert.Contains("795000", Messages(result));
        await _game.DidNotReceiveWithAnyArgs().SendOfferAsync();
    }

    [Fact]
    public async Task A_fee_further_than_the_buttons_go_in_one_call_is_not_sent()
    {
        var result = await _transfers.MakeOfferAsync(Borges, OfferTerms.Fee, 50_000_000, null, apply: true);

        Assert.Contains("press", Messages(result));
        await _game.Received(1).StepFeeAsync(true, Arg.Any<CancellationToken>());
        await _game.DidNotReceiveWithAnyArgs().SendOfferAsync();
    }

    [Fact]
    public async Task A_fee_the_game_stops_moving_is_not_sent()
    {
        _game.StepFeeAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(_ => Panel());

        var result = await _transfers.MakeOfferAsync(Borges, OfferTerms.Fee, 790_000, null, apply: true);

        Assert.Contains("680000", Messages(result));
        await _game.DidNotReceiveWithAnyArgs().SendOfferAsync();
    }

    [Fact]
    public async Task A_panel_for_another_player_is_not_sent()
    {
        _panelPlayer = "(Walter)";

        var result = await _transfers.MakeOfferAsync(Borges, OfferTerms.Fee, 790_000, null, apply: true);

        Assert.Contains("Walter", Messages(result));
        await _game.DidNotReceiveWithAnyArgs().StepFeeAsync(default);
        await _game.DidNotReceiveWithAnyArgs().SendOfferAsync();
    }

    [Fact]
    public async Task A_panel_that_does_not_show_sends_nothing()
    {
        _game.OpenOfferPanelAsync(Borges, Arg.Any<CancellationToken>()).Returns((OfferPanel?)null);

        var offer = (await _transfers.MakeOfferAsync(Borges, OfferTerms.Fee, 790_000, null, apply: true)).Value;

        Assert.False(offer.Sent);
        Assert.Contains(offer.Notes, note => note.Contains("didn't show"));
        await _game.DidNotReceiveWithAnyArgs().SendOfferAsync();
    }

    [Fact]
    public async Task An_offer_panel_already_open_is_refused_and_nothing_opens()
    {
        _game.ReadOfferPanelAsync(Arg.Any<CancellationToken>()).Returns(Panel());

        var result = await _transfers.MakeOfferAsync(Borges, OfferTerms.Fee, 790_000, null, apply: true);

        Assert.Contains("already open", Messages(result));
        await _game.DidNotReceiveWithAnyArgs().OpenOfferPanelAsync(default);
        await _saveGuard.DidNotReceiveWithAnyArgs().PrepareWriteAsync(default);
    }

    [Theory]
    [InlineData("Kr 5 mill", 5_000_000, true)]
    [InlineData("Kr 1,05 mill", 1_050_000, true)]
    [InlineData("Kr 1,05 mill", 1_100_000, false)]
    [InlineData("Kr 990k", 990_000, true)]
    [InlineData("Kr 990k", 980_000, false)]
    [InlineData("R$1.05 MI", 1_050_000, true)]
    [InlineData("R$990 mil", 990_000, true)]
    [InlineData("R$990 mil", 990_000_000, false)]
    [InlineData("something else", 123, true)]
    public void The_fee_shown_short_is_checked_against_the_field(string preview, long fee, bool shows)
    {
        Assert.Equal(shows, FootballManager.Infrastructure.Clients.TransferBridgeClient.Shows(preview, fee));
    }

    [Fact]
    public async Task A_dry_run_of_the_director_s_suggestion_reads_the_terms_closes_the_panel_and_sends_nothing()
    {
        OpenAfterwards();

        var offer = (await _transfers.MakeOfferAsync(Borges, OfferTerms.DirectorSuggestion, null, null, apply: false)).Value;

        Assert.False(offer.Sent);
        Assert.Equal("Kr 27mill", offer.TotalCost);
        Assert.Equal("Sum", Assert.Single(offer.Terms).Label);
        await _game.Received(1).PressAsync(OfferPanelButton.UseDirectorSuggestion, Arg.Any<CancellationToken>());
        await _game.Received(1).PressAsync(OfferPanelButton.Close, Arg.Any<CancellationToken>());
        await _game.DidNotReceiveWithAnyArgs().SendOfferAsync();
        await _saveGuard.DidNotReceiveWithAnyArgs().PrepareWriteAsync(default);
    }

    [Fact]
    public async Task The_club_s_demands_go_when_the_total_is_the_one_agreed()
    {
        OpenAfterwards();

        var offer = (await _transfers.MakeOfferAsync(Borges, OfferTerms.ClubDemands, null, "Kr 27mill", apply: true)).Value;

        Assert.True(offer.Sent);
        await _game.Received(1).PressAsync(OfferPanelButton.SuggestTerms, Arg.Any<CancellationToken>());
        await _game.Received(1).SendOfferAsync(Arg.Any<CancellationToken>());
        await _game.DidNotReceive().PressAsync(OfferPanelButton.Close, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_club_s_demands_are_not_sent_when_the_total_changed_and_the_panel_is_closed()
    {
        OpenAfterwards();

        var result = await _transfers.MakeOfferAsync(Borges, OfferTerms.ClubDemands, null, "Kr 49mill", apply: true);

        Assert.Contains("not Kr 49mill", Messages(result));
        Assert.Contains("closed", Messages(result));
        await _game.DidNotReceiveWithAnyArgs().SendOfferAsync();
        await _game.Received(1).PressAsync(OfferPanelButton.Close, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Applying_terms_from_a_button_needs_the_total_agreed()
    {
        var result = await _transfers.MakeOfferAsync(Borges, OfferTerms.ClubDemands, null, null, apply: true);

        Assert.Contains("expectedTotal", Messages(result));
        await _game.DidNotReceiveWithAnyArgs().OpenOfferPanelAsync(default);
    }

    [Fact]
    public async Task A_fee_with_terms_from_a_button_is_refused()
    {
        var result = await _transfers.MakeOfferAsync(Borges, OfferTerms.DirectorSuggestion, 790_000, null, apply: false);

        Assert.Contains("leave fee out", Messages(result));
    }

    [Fact]
    public async Task The_club_s_demands_already_in_the_panel_are_read_as_they_stand()
    {
        _canSuggest = false;
        OpenAfterwards();

        var offer = (await _transfers.MakeOfferAsync(Borges, OfferTerms.ClubDemands, null, null, apply: false)).Value;

        Assert.Equal("Kr 27mill", offer.TotalCost);
        Assert.Contains(offer.Notes, note => note.Contains("already filled in"));
        await _game.DidNotReceive().PressAsync(OfferPanelButton.SuggestTerms, Arg.Any<CancellationToken>());
        await _game.Received(1).PressAsync(OfferPanelButton.Close, Arg.Any<CancellationToken>());
    }

    // Seen in FM27 on reopening the panel after the club's demands were asked for: "Budet vårt på ... er akseptert",
    // with "Legg inn bud" and "Trekk tilbake bud" and neither "Foreslå vilkår" nor "Aksepter krav".
    [Fact]
    public async Task Terms_the_club_already_accepted_in_the_panel_are_read_as_they_stand()
    {
        _canSuggest = false;
        _agreed = true;
        OpenAfterwards();

        var offer = (await _transfers.MakeOfferAsync(Borges, OfferTerms.ClubDemands, null, null, apply: false)).Value;

        Assert.Equal("Kr 27mill", offer.TotalCost);
        Assert.Contains(offer.Notes, note => note.Contains("already accepted"));
        await _game.DidNotReceive().PressAsync(OfferPanelButton.SuggestTerms, Arg.Any<CancellationToken>());
        await _game.Received(1).PressAsync(OfferPanelButton.Close, Arg.Any<CancellationToken>());
        await _game.DidNotReceiveWithAnyArgs().SendOfferAsync();
    }

    [Fact]
    public async Task A_button_the_game_refuses_closes_the_panel_and_sends_nothing()
    {
        OpenAfterwards();
        _game.PressAsync(OfferPanelButton.UseDirectorSuggestion, Arg.Any<CancellationToken>())
            .Returns<OfferPanel?>(_ => throw new GameRejectedException("The offer panel shows no button for UseDirectorSuggestion now."));

        var result = await _transfers.MakeOfferAsync(Borges, OfferTerms.DirectorSuggestion, null, null, apply: false);

        Assert.Contains("closed", Messages(result));
        await _game.Received(1).PressAsync(OfferPanelButton.Close, Arg.Any<CancellationToken>());
        await _game.DidNotReceiveWithAnyArgs().SendOfferAsync();
    }

    // The panel isn't open as the call begins, then is (for the button press and the close); the button fills it in,
    // and the close shuts it.
    private void OpenAfterwards()
    {
        _game.ReadOfferPanelAsync(Arg.Any<CancellationToken>()).Returns((OfferPanel?)null, Panel(), Panel());
        _game.PressAsync(Arg.Any<OfferPanelButton>(), Arg.Any<CancellationToken>()).Returns(call =>
            call.Arg<OfferPanelButton>() == OfferPanelButton.Close
                ? null
                : new OfferPanel
                {
                    Player = _panelPlayer, Club = "Mirassol", Fee = 7_000_000, TotalCost = "Kr 27mill",
                    Terms = [new OfferTerm { Label = "Sum", Value = "Kr 7mill | 7000000" }],
                    Texts = ["Mirassol", _panelPlayer, "Kr 7mill"]
                });
    }

    private OfferPanel Panel(params string[] extra)
    {
        return new OfferPanel
        {
            Player = _panelPlayer,
            Club = "Mirassol",
            Fee = _fee,
            CanSuggestTerms = _canSuggest,
            CanUseDirectorSuggestion = true,
            ShowsClubDemands = !_canSuggest && !_agreed,
            ShowsAgreedTerms = _agreed,
            TotalCost = "Kr 27mill",
            Advice = ["Meu ponto de partida seria R$2.05 MI à vista."],
            Texts = ["Mirassol", _panelPlayer, .. extra]
        };
    }

    private static string Messages<T>(Result<T> result)
    {
        Assert.True(result.IsFailed);
        return string.Join(" ", result.Errors.OfType<ValidationError>().SelectMany(error => error.ErrorMessages));
    }
}
