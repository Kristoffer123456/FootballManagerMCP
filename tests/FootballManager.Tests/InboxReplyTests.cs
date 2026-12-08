using FluentResults;
using FootballManager.Application.Interfaces;
using FootballManager.Application.ResultErrors;
using FootballManager.Application.Services;
using FootballManager.Domain.Messages;
using FootballManager.Domain.Saves;
using NSubstitute;

namespace FootballManager.Tests;

public class InboxReplyTests
{
    private const int CodeOfConduct = 7;
    private const int Board = 5;

    private readonly IInboxGameClient _game = Substitute.For<IInboxGameClient>();
    private readonly ISaveGuard _saveGuard = Substitute.For<ISaveGuard>();
    private readonly InboxService _inbox;

    public InboxReplyTests()
    {
        _game.GetMessageOptionsAsync(CodeOfConduct, Arg.Any<CancellationToken>()).Returns(_ => ConductMessage());
        _game.GetMessageOptionsAsync(Board, Arg.Any<CancellationToken>()).Returns(_ => BoardMessage());
        _saveGuard.PrepareWriteAsync(Arg.Any<CancellationToken>())
            .Returns(Result.Ok(new SaveClearance { SaveName = "MCPFM investigation", IsTestSave = true }));
        _inbox = new InboxService(_game, _saveGuard);
    }

    [Fact]
    public async Task The_options_say_which_ones_open_a_flow_and_how_many_answers_are_still_needed()
    {
        var options = (await _inbox.GetMessageOptionsAsync(Board)).Value;

        Assert.Equal(3, options.RequiredResponses);
        Assert.True(options.HasRequiredAction);
        Assert.Null(options.Options[0].Flow);
        Assert.Equal("negotiate the board's vision", options.Options[1].Flow);
        Assert.Equal("the club's vision screen", options.Options[2].Flow);
    }

    [Fact]
    public async Task A_message_the_inbox_doesnt_hold_is_not_found()
    {
        var result = await _inbox.GetMessageOptionsAsync(999);

        Assert.True(result.HasError<EntityDoesNotExistError>());
    }

    [Fact]
    public async Task A_dry_run_shows_the_option_and_sends_nothing()
    {
        var reply = (await _inbox.ReplyAsync(CodeOfConduct, 2, apply: false)).Value;

        Assert.False(reply.Applied);
        Assert.Equal("Be assistenten om å velge", reply.Option.Title);
        Assert.Equal(3, reply.Option.ResponseValue);
        Assert.Equal(1, reply.RequiredResponses);
        await _saveGuard.DidNotReceiveWithAnyArgs().PrepareWriteAsync(default);
        await _game.DidNotReceiveWithAnyArgs().SendReplyAsync(default, default, default);
    }

    [Theory]
    [InlineData(4)]
    [InlineData(-1)]
    public async Task An_option_the_message_doesnt_have_is_refused_and_nothing_is_sent(int option)
    {
        var result = await _inbox.ReplyAsync(CodeOfConduct, option, apply: true);

        Assert.Contains("0 Bekreft, 1 Avslå, 2 Be assistenten om å velge", Messages(result));
        await _saveGuard.DidNotReceiveWithAnyArgs().PrepareWriteAsync(default);
        await _game.DidNotReceiveWithAnyArgs().SendReplyAsync(default, default, default);
    }

    [Fact]
    public async Task An_option_that_opens_a_flow_is_refused_with_what_it_opens()
    {
        var result = await _inbox.ReplyAsync(Board, 1, apply: true);

        Assert.Contains("negotiate the board's vision", Messages(result));
        await _saveGuard.DidNotReceiveWithAnyArgs().PrepareWriteAsync(default);
        await _game.DidNotReceiveWithAnyArgs().SendReplyAsync(default, default, default);
    }

    [Fact]
    public async Task A_disabled_option_is_refused()
    {
        var result = await _inbox.ReplyAsync(CodeOfConduct, 3, apply: true);

        Assert.Contains("disabled", Messages(result));
        await _game.DidNotReceiveWithAnyArgs().SendReplyAsync(default, default, default);
    }

    [Fact]
    public async Task An_apply_clears_the_save_sends_the_options_answer_and_reads_the_message_back()
    {
        var answered = ConductMessage();
        answered.HasReplied = true;
        answered.RequiredResponses = 0;
        _game.GetMessageOptionsAsync(CodeOfConduct, Arg.Any<CancellationToken>()).Returns(ConductMessage(), answered);

        var reply = (await _inbox.ReplyAsync(CodeOfConduct, 2, apply: true)).Value;

        Received.InOrder(() =>
        {
            _saveGuard.PrepareWriteAsync(Arg.Any<CancellationToken>());
            _game.SendReplyAsync(CodeOfConduct, 1, 3, Arg.Any<CancellationToken>());
        });
        Assert.True(reply.Applied);
        Assert.True(reply.HasReplied);
        Assert.Equal(0, reply.RequiredResponses);
        Assert.Contains(reply.Notes, note => note.Contains("MCPFM investigation"));
    }

    [Fact]
    public async Task An_apply_the_save_guard_refuses_sends_nothing()
    {
        _saveGuard.PrepareWriteAsync(Arg.Any<CancellationToken>())
            .Returns(Result.Fail<SaveClearance>(new SaveRefusedError("Another save is loaded.")));

        var result = await _inbox.ReplyAsync(CodeOfConduct, 0, apply: true);

        Assert.Contains("Another save is loaded.", Messages(result));
        await _game.DidNotReceiveWithAnyArgs().SendReplyAsync(default, default, default);
    }

    [Fact]
    public async Task A_message_already_answered_is_refused()
    {
        var answered = ConductMessage();
        answered.HasReplied = true;
        _game.GetMessageOptionsAsync(CodeOfConduct, Arg.Any<CancellationToken>()).Returns(answered);

        var result = await _inbox.ReplyAsync(CodeOfConduct, 0, apply: true);

        Assert.Contains("already answered", Messages(result));
        await _game.DidNotReceiveWithAnyArgs().SendReplyAsync(default, default, default);
    }

    [Fact]
    public async Task A_dry_run_shows_the_games_confirmation_text_and_sends_nothing()
    {
        _game.GetMessageOptionsAsync(CounterOffer, Arg.Any<CancellationToken>()).Returns(_ => CounterOfferMessage());

        var reply = (await _inbox.ReplyAsync(CounterOffer, 0, apply: false)).Value;

        Assert.False(reply.Applied);
        Assert.Contains(reply.Notes, note => note.Contains("Er du sikker?"));
        await _game.DidNotReceiveWithAnyArgs().SendReplyAsync(default, default, default);
    }

    [Fact]
    public async Task An_option_without_an_answer_value_is_refused()
    {
        _game.GetMessageOptionsAsync(CounterOffer, Arg.Any<CancellationToken>()).Returns(_ => CounterOfferMessage());

        var result = await _inbox.ReplyAsync(CounterOffer, 1, apply: true);

        Assert.Contains("no answer id and value", Messages(result));
        await _saveGuard.DidNotReceiveWithAnyArgs().PrepareWriteAsync(default);
        await _game.DidNotReceiveWithAnyArgs().SendReplyAsync(default, default, default);
    }

    [Fact]
    public async Task The_tutorial_button_is_known_by_its_event_whatever_its_title()
    {
        _game.GetMessageOptionsAsync(CounterOffer, Arg.Any<CancellationToken>()).Returns(_ => CounterOfferMessage());

        var options = (await _inbox.GetMessageOptionsAsync(CounterOffer)).Value;

        Assert.Equal("the assistant's tutorial introduction", options.Options[2].Flow);
        Assert.Equal("the contract negotiation panel", options.Options[3].Flow);
    }

    private const int CounterOffer = 9;

    private static MessageOptions CounterOfferMessage() => new()
    {
        MessageId = CounterOffer,
        Title = "Motbud",
        CanReply = true,
        Options =
        [
            new() { Index = 0, Title = "Godta", Event = 27, ResponseId = 4, ResponseValue = 1, Confirmation = "Er du sikker?" },
            new() { Index = 1, Title = "Uten verdi", Event = 27, ResponseId = 4 },
            new() { Index = 2, Title = "Start", Event = 1231635054 },
            new() { Index = 3, Title = "Forhandle", Event = 0, NewsAction = 7 }
        ]
    };

    private static MessageOptions ConductMessage() => new()
    {
        MessageId = CodeOfConduct,
        Title = "Fastsett adferdsregler",
        CanReply = true,
        HasRequiredAction = true,
        RequiredResponses = 1,
        Options =
        [
            new() { Index = 0, Title = "Bekreft", Event = 27, ResponseId = 1, ResponseValue = 1 },
            new() { Index = 1, Title = "Avslå", Event = 27, ResponseId = 1, ResponseValue = 2 },
            new() { Index = 2, Title = "Be assistenten om å velge", Event = 27, ResponseId = 1, ResponseValue = 3 },
            new() { Index = 3, Title = "Deaktivert", Event = 27, ResponseId = 1, ResponseValue = 4, IsDisabled = true }
        ]
    };

    private static MessageOptions BoardMessage() => new()
    {
        MessageId = Board,
        Title = "Klubbens visjon",
        CanReply = true,
        HasRequiredAction = true,
        RequiredResponses = 3,
        Options =
        [
            new() { Index = 0, Title = "Godta nåværende visjon", Event = 27, ResponseId = 1, ResponseValue = 2 },
            new() { Index = 1, Title = "Forhandle", Event = 0, NewsAction = 108 },
            new() { Index = 2, Title = "Se klubbens visjon", Event = 0, NewsAction = 173 }
        ]
    };

    private static string Messages<T>(Result<T> result)
    {
        return string.Join(" ", result.Errors.OfType<ValidationError>().SelectMany(error => error.ErrorMessages));
    }
}
