using FootballManager.Application.Exceptions;
using FootballManager.Application.Interfaces;
using FootballManager.Application.ResultErrors;
using FootballManager.Application.Services;
using FootballManager.Domain.Contracts;
using NSubstitute;

namespace FootballManager.Tests;

public class ContractTalksServiceTests
{
    private const int Saevar = 39053304;

    private readonly IContractTalksGameClient _game = Substitute.For<IContractTalksGameClient>();
    private readonly ContractTalksService _service;
    private ContractTalks _talks = Talks();

    public ContractTalksServiceTests()
    {
        _game.ReadAsync(Saevar, Arg.Any<CancellationToken>()).Returns(_ => _talks);
        _service = new ContractTalksService(_game);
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
                Lines = [new ContractTalksLine { Text = "Min klient trenger følgende innledende garantier ..." }]
            },
            ContractAgent = new ContractTalksAgent { Lines = [new ContractTalksLine { Text = "Her er min klients åpningskrav:" }] }
        };
    }
}
