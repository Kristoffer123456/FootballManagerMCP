using FluentResults;
using FootballManager.Application.Exceptions;
using FootballManager.Application.Interfaces;
using FootballManager.Application.ResultErrors;
using FootballManager.Application.Services;
using FootballManager.Domain.Scouting;
using FootballManager.Domain.Transfers;
using NSubstitute;

namespace FootballManager.Tests;

public class PlayerTransferStatusServiceTests
{
    private const int Aalberg = 2002084591;

    private readonly IPlayerTransferStatusGameClient _game = Substitute.For<IPlayerTransferStatusGameClient>();
    private readonly ITransferActivityService _activity = Substitute.For<ITransferActivityService>();
    private readonly IScoutingEditorGameClient _menus = Substitute.For<IScoutingEditorGameClient>();
    private readonly List<TransferNegotiation> _negotiations = [];
    private readonly PlayerTransferStatusService _service;

    public PlayerTransferStatusServiceTests()
    {
        _game.ReadAsync(Aalberg, Arg.Any<CancellationToken>()).Returns(_ => new PlayerTransferStatus
        {
            PlayerId = Aalberg, Name = "Espen Aalberg", Club = "KFUM Oslo", RequiresPromises = true
        });
        _activity.GetTransferActivityAsync(Arg.Any<CancellationToken>())
            .Returns(_ => Result.Ok(new TransferActivity { Counts = new TransferOfferCounts(), Negotiations = _negotiations }));
        _menus.GetOfferedActionsAsync(Aalberg, Arg.Any<CancellationToken>())
            .Returns([PlayerMenuAction.MakeOffer, PlayerMenuAction.AddToShortlist, PlayerMenuAction.AssignScout]);
        _service = new PlayerTransferStatusService(_game, _activity, _menus);
    }

    [Fact]
    public async Task A_player_no_list_holds_is_not_found()
    {
        var result = await _service.GetAsync(7);

        Assert.True(result.HasError<EntityDoesNotExistError>());
    }

    [Fact]
    public async Task Only_the_players_own_negotiations_are_kept()
    {
        _negotiations.Add(Negotiation(Aalberg, "Tilbud sendt"));
        _negotiations.Add(Negotiation(5, "Tilbud mottatt"));

        var status = (await _service.GetAsync(Aalberg)).Value;

        Assert.Equal("Tilbud sendt", Assert.Single(status.Negotiations).Status);
        Assert.DoesNotContain(status.Notes, note => note.Contains("no offer for him", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_pursuit_with_nothing_under_way_says_so_and_names_the_promises()
    {
        var status = (await _service.GetAsync(Aalberg)).Value;

        Assert.Empty(status.Negotiations);
        Assert.Contains(status.Notes, note => note.Contains("no offer for him under way", StringComparison.Ordinal));
        Assert.Contains(status.Notes, note => note.Contains("promises", StringComparison.Ordinal));
    }

    [Fact]
    public async Task The_menu_shows_only_its_recruitment_entries()
    {
        var status = (await _service.GetAsync(Aalberg)).Value;

        Assert.Equal(["MakeOffer"], status.MenuActions);
    }

    [Fact]
    public async Task A_game_that_is_gone_is_unavailable()
    {
        _game.ReadAsync(Aalberg, Arg.Any<CancellationToken>()).Returns<PlayerTransferStatus?>(_ => throw new GameUnavailableException("No save."));

        var result = await _service.GetAsync(Aalberg);

        Assert.True(result.HasError<GameUnavailableError>());
    }

    private static TransferNegotiation Negotiation(int playerId, string status)
    {
        return new TransferNegotiation { PlayerId = playerId, PlayerName = "x", Status = status };
    }
}
