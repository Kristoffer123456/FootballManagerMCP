using FluentResults;
using FootballManager.Application.Exceptions;
using FootballManager.Application.Interfaces;
using FootballManager.Application.ResultErrors;
using FootballManager.Application.Services;
using FootballManager.Domain.Contracts;
using FootballManager.Domain.Scouting;
using FootballManager.Domain.Saves;
using NSubstitute;

namespace FootballManager.Tests;

public class ContractTalksServiceTests
{
    private const int Saevar = 39053304;

    private readonly IContractTalksGameClient _game = Substitute.For<IContractTalksGameClient>();
    private readonly ISaveGuard _saveGuard = Substitute.For<ISaveGuard>();
    private readonly ContractTalksService _service;
    private ContractTalks _talks = Talks();

    public ContractTalksServiceTests()
    {
        _game.ReadAsync(Saevar, Arg.Any<CancellationToken>()).Returns(_ => _talks);
        _game.OpenAsync(Saevar, Arg.Any<CancellationToken>()).Returns(true);
        _game.PressAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);
        _saveGuard.PrepareWriteAsync(Arg.Any<CancellationToken>())
            .Returns(Result.Ok(new SaveClearance { SaveName = "MCPFM investigation", IsTestSave = true }));
        _service = new ContractTalksService(_game, _saveGuard);
    }

    [Fact]
    public async Task A_player_no_list_holds_is_not_found()
    {
        var result = await _service.GetAsync(7);

        Assert.True(result.HasError<EntityDoesNotExistError>());
    }

    [Fact]
    public async Task A_player_who_wont_talk_is_unwilling_and_says_why()
    {
        _talks.Willing = false;
        _talks.Willingness = "Han er ikke interessert i kontraktssamtaler.\n\nHan er ikke interessert som følge av å bli regnet som overflødig.";

        var talks = (await _service.GetAsync(Saevar)).Value;

        Assert.Equal(ContractTalksStage.Unwilling, talks.Stage);
        Assert.Contains(talks.Notes, note => note.EndsWith(
            "kontraktssamtaler. Han er ikke interessert som følge av å bli regnet som overflødig.", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Promises_not_yet_agreed_come_first()
    {
        var talks = (await _service.GetAsync(Saevar)).Value;

        Assert.Equal(ContractTalksStage.Promises, talks.Stage);
        Assert.Contains(talks.Notes, note => note.Contains("promises come first", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Agreed_promises_leave_the_contract()
    {
        _talks.PromisesAgreed = true;

        var talks = (await _service.GetAsync(Saevar)).Value;

        Assert.Equal(ContractTalksStage.Contract, talks.Stage);
        Assert.DoesNotContain(talks.Notes, note => note.Contains("Nothing shows talks under way", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_player_without_promises_talks_about_the_contract()
    {
        _talks.RequiresPromises = false;

        Assert.Equal(ContractTalksStage.Contract, (await _service.GetAsync(Saevar)).Value.Stage);
    }

    [Fact]
    public async Task Talks_without_a_line_of_the_managers_are_what_the_agent_would_open_with()
    {
        var talks = (await _service.GetAsync(Saevar)).Value;

        Assert.Contains(talks.Notes, note => note.Contains("Nothing shows talks under way", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_line_of_the_managers_shows_talks_under_way()
    {
        _talks.PromisesAgent!.Lines.Insert(0, new ContractTalksLine { FromManager = true, Text = "Forhandle om kontrakt" });

        var talks = (await _service.GetAsync(Saevar)).Value;

        Assert.DoesNotContain(talks.Notes, note => note.Contains("Nothing shows talks under way", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_game_that_is_gone_is_unavailable()
    {
        _game.ReadAsync(Saevar, Arg.Any<CancellationToken>()).Returns<ContractTalks?>(_ => throw new GameUnavailableException("No save."));

        var result = await _service.GetAsync(Saevar);

        Assert.True(result.HasError<GameUnavailableError>());
    }

    [Fact]
    public async Task A_button_the_agent_does_not_show_is_refused_naming_those_he_does()
    {
        var result = await _service.PressAsync(Saevar, "Sluttfør avtale", apply: true);

        var error = Assert.Single(result.Errors.OfType<ValidationError>());
        Assert.Contains("'Gjennomfør løfter'", Assert.Single(error.ErrorMessages), StringComparison.Ordinal);
        await _game.DidNotReceiveWithAnyArgs().OpenAsync(default);
    }

    [Fact]
    public async Task A_greyed_out_button_is_refused()
    {
        _talks.PromisesAgent!.Actions[1].Enabled = false;

        var result = await _service.PressAsync(Saevar, "Gjennomfør løfter", apply: true);

        Assert.True(result.HasError<ValidationError>());
        await _game.DidNotReceiveWithAnyArgs().OpenAsync(default);
    }

    [Fact]
    public async Task A_button_that_ends_the_talks_is_refused()
    {
        var result = await _service.PressAsync(Saevar, "avlys forhandlinger", apply: true);

        Assert.Contains("ends the talks", Assert.Single(result.Errors.OfType<ValidationError>()).ErrorMessages.Single(),
            StringComparison.Ordinal);
        await _game.DidNotReceiveWithAnyArgs().OpenAsync(default);
    }

    private const string EndConfirmation = "Er du sikker på at du ønsker å avlyse forhandlingene? Avtalen vil bli kansellert…";

    [Fact]
    public async Task Ending_the_talks_without_the_games_confirmation_is_refused()
    {
        _talks.PromisesAgent!.Actions[0].Confirmation = EndConfirmation;

        var result = await _service.PressAsync(Saevar, "Avlys forhandlinger", apply: true, expectedConfirmation: "Ja");

        Assert.Contains(EndConfirmation, Assert.Single(result.Errors.OfType<ValidationError>()).ErrorMessages.Single(),
            StringComparison.Ordinal);
        await _game.DidNotReceiveWithAnyArgs().OpenAsync(default);
    }

    [Fact]
    public async Task A_dry_run_of_ending_the_talks_gives_the_games_confirmation()
    {
        _talks.PromisesAgent!.Actions[0].Confirmation = EndConfirmation;

        var press = (await _service.PressAsync(Saevar, "Avlys forhandlinger", apply: false)).Value;

        Assert.Equal(EndConfirmation, press.Confirmation);
        Assert.Contains(press.Notes, note => note.Contains("can't be undone", StringComparison.Ordinal));
        await _game.DidNotReceiveWithAnyArgs().OpenAsync(default);
    }

    [Fact]
    public async Task The_talks_are_ended_by_answering_the_games_confirmation()
    {
        _talks.PromisesAgent!.Actions[0].Confirmation = EndConfirmation;
        _game.ConfirmAsync(EndConfirmation, Arg.Any<CancellationToken>())
            .Returns(new DialogAnswer { State = DialogState.Answered, Text = "Avlys forhandlinger: " + EndConfirmation });

        var press = (await _service.PressAsync(Saevar, "Avlys forhandlinger", apply: true, expectedConfirmation: EndConfirmation)).Value;

        Assert.True(press.Applied);
        Assert.Contains(press.Notes, note => note.Contains("answered Yes", StringComparison.Ordinal));
        Received.InOrder(() =>
        {
            _game.PressAsync("Avlys forhandlinger", Arg.Any<CancellationToken>());
            _game.ConfirmAsync(EndConfirmation, Arg.Any<CancellationToken>());
            _game.CloseAsync(Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task Another_dialog_is_left_unanswered()
    {
        _talks.PromisesAgent!.Actions[0].Confirmation = EndConfirmation;
        _game.ConfirmAsync(EndConfirmation, Arg.Any<CancellationToken>())
            .Returns(new DialogAnswer { State = DialogState.NotAnswered, Text = "Noe annet" });

        var press = (await _service.PressAsync(Saevar, "Avlys forhandlinger", apply: true, expectedConfirmation: EndConfirmation)).Value;

        Assert.Contains(press.Notes, note => note.Contains("wasn't answered", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_dry_run_presses_nothing_and_says_opening_starts_the_talks()
    {
        var press = (await _service.PressAsync(Saevar, "gjennomfør løfter", apply: false)).Value;

        Assert.Equal(("Gjennomfør løfter", ContractTalksStage.Promises, false), (press.Button, press.Stage, press.Applied));
        Assert.Contains(press.Notes, note => note.Contains("opening them starts them", StringComparison.Ordinal));
        await _saveGuard.DidNotReceiveWithAnyArgs().PrepareWriteAsync(default);
        await _game.DidNotReceiveWithAnyArgs().OpenAsync(default);
    }

    [Fact]
    public async Task A_press_opens_the_talks_presses_closes_and_gives_the_agents_reply()
    {
        var after = Talks();
        after.PromisesAgent!.Lines.Add(new ContractTalksLine { FromManager = true, Text = "Gjennomfør løfter" });
        after.PromisesAgent.Lines.Add(new ContractTalksLine { Text = "Tiden er inne for å ta for oss detaljene." });
        _game.PressAsync("Gjennomfør løfter", Arg.Any<CancellationToken>()).Returns(_ =>
        {
            _talks = after;
            return true;
        });

        var press = (await _service.PressAsync(Saevar, "Gjennomfør løfter", apply: true)).Value;

        Assert.True(press.Applied);
        Assert.Equal(["Tiden er inne for å ta for oss detaljene."], press.AgentReply);
        Assert.Same(after, press.Talks);
        Received.InOrder(() =>
        {
            _saveGuard.PrepareWriteAsync(Arg.Any<CancellationToken>());
            _game.OpenAsync(Saevar, Arg.Any<CancellationToken>());
            _game.PressAsync("Gjennomfør løfter", Arg.Any<CancellationToken>());
            _game.CloseAsync(Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task Talks_that_do_not_show_are_closed_again_with_nothing_pressed()
    {
        _game.OpenAsync(Saevar, Arg.Any<CancellationToken>()).Returns(false);

        var result = await _service.PressAsync(Saevar, "Gjennomfør løfter", apply: true);

        Assert.True(result.HasError<GameUnavailableError>());
        await _game.DidNotReceiveWithAnyArgs().PressAsync(default!);
        await _game.Received(1).CloseAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_save_the_guard_refuses_is_not_touched()
    {
        _saveGuard.PrepareWriteAsync(Arg.Any<CancellationToken>())
            .Returns(Result.Fail<SaveClearance>(new SaveRefusedError("Real save.")));

        var result = await _service.PressAsync(Saevar, "Gjennomfør løfter", apply: true);

        Assert.True(result.HasError<SaveRefusedError>());
        await _game.DidNotReceiveWithAnyArgs().OpenAsync(default);
    }

    [Fact]
    public async Task A_contract_button_needs_the_terms_the_user_agreed_to()
    {
        _talks.PromisesAgreed = true;

        var result = await _service.PressAsync(Saevar, "Sluttfør avtale", apply: true, "Kr 1 300 000 p/å", "3 år (Sep 2028 - Des 2031)");

        Assert.Contains("Kr\u00A01\u00A0350\u00A0000 p/å", Assert.Single(result.Errors.OfType<ValidationError>()).ErrorMessages.Single(),
            StringComparison.Ordinal);
        await _game.DidNotReceiveWithAnyArgs().OpenAsync(default);
    }

    [Fact]
    public async Task A_contract_button_is_pressed_on_the_terms_written_with_plain_spaces()
    {
        _talks.PromisesAgreed = true;

        var press = (await _service.PressAsync(
            Saevar, "Sluttfør avtale", apply: true, "Kr 1 350 000 p/å", "3 år (sep 2028 - des 2031)")).Value;

        Assert.True(press.Applied);
        await _game.Received(1).PressAsync("Sluttfør avtale", Arg.Any<CancellationToken>());
    }

    private static ContractTalks Talks()
    {
        return new ContractTalks
        {
            PlayerId = Saevar,
            Name = "Sævar Atli Magnússon",
            RequiresPromises = true,
            PromisesAgreed = false,
            Willing = true,
            PromisesAgent = new ContractTalksAgent
            {
                Lines = [new ContractTalksLine { Text = "Min klient trenger følgende innledende garantier ..." }],
                Actions =
                [
                    new ContractTalksAction { Title = "Avlys forhandlinger", Enabled = true, EndsTalks = true },
                    new ContractTalksAction { Title = "Gjennomfør løfter", Enabled = true, Recommended = true }
                ]
            },
            ContractAgent = new ContractTalksAgent
            {
                Lines = [new ContractTalksLine { Text = "Her er min klients åpningskrav:" }],
                Actions =
                [
                    new ContractTalksAction { Title = "Avlys forhandlinger", Enabled = true, EndsTalks = true },
                    new ContractTalksAction { Title = "Sluttfør avtale", Enabled = true, Recommended = true }
                ]
            },
            Terms = new ContractTerms { Wage = "Kr\u00A01\u00A0350\u00A0000 p/å", Length = "3 år (Sep 2028 - Des 2031)" }
        };
    }
}
