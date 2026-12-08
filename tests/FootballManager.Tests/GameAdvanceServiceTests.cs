using FluentResults;
using FootballManager.Application.Interfaces;
using FootballManager.Application.ResultErrors;
using FootballManager.Application.Services;
using FootballManager.Domain.Messages;
using FootballManager.Domain.Saves;
using FootballManager.Domain.Status;
using NSubstitute;

namespace FootballManager.Tests;

public class GameAdvanceServiceTests
{
    private readonly IContinueGameClient _game = Substitute.For<IContinueGameClient>();
    private readonly IInboxGameClient _inbox = Substitute.For<IInboxGameClient>();
    private readonly ISaveGuard _saveGuard = Substitute.For<ISaveGuard>();
    private readonly List<InboxMessage> _messages = [];
    private readonly Dictionary<int, MessageOptions> _options = [];
    private readonly GameAdvanceService _service;

    private ContinueStatus _status = Status(GameAdvanceService.CanContinue, "2028-08-20");

    public GameAdvanceServiceTests()
    {
        _game.ReadAsync(Arg.Any<CancellationToken>()).Returns(_ => _status);
        _game.OpenUnreadMessagesAsync(Arg.Any<CancellationToken>()).Returns(_ =>
        {
            var unread = _messages.Where(message => !message.IsRead).ToList();
            unread.ForEach(message => message.IsRead = true);

            if (unread.Count > 0 && _status.State == GameAdvanceService.Messages)
            {
                _status = Status(GameAdvanceService.CanContinue, _status.Date);
            }

            return unread.Select(message => message.Title).ToList();
        });
        _inbox.GetInboxAsync(Arg.Any<bool>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(call => new Inbox
            {
                Messages = _messages.Where(message => !call.ArgAt<bool>(0) || !message.IsRead).Reverse().ToList()
            });
        _inbox.GetMessageOptionsAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(call => _options.GetValueOrDefault(call.ArgAt<int>(0))
                             ?? new MessageOptions { MessageId = call.ArgAt<int>(0) });
        _saveGuard.PrepareWriteAsync(Arg.Any<CancellationToken>())
            .Returns(Result.Ok(new SaveClearance { SaveName = "MCPFM investigation", IsTestSave = true }));
        _service = new GameAdvanceService(_game, _inbox, _saveGuard, TimeProvider.System);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(32)]
    public async Task Days_outside_one_to_a_month_are_refused(int days)
    {
        var result = await _service.AdvanceAsync(days, null, apply: true);

        Assert.True(result.HasError<ValidationError>());
        await _game.DidNotReceiveWithAnyArgs().PressAsync(default);
    }

    [Fact]
    public async Task A_dry_run_presses_nothing_and_says_where_continue_stands()
    {
        var advance = (await _service.AdvanceAsync(3, "Aalberg", apply: false)).Value;

        Assert.False(advance.Applied);
        Assert.Equal(AdvanceStop.NotApplied, advance.StoppedBecause);
        Assert.Contains("2028-08-23", advance.Notes.Single());
        await _game.DidNotReceiveWithAnyArgs().PressAsync(default);
        await _saveGuard.DidNotReceiveWithAnyArgs().PrepareWriteAsync(default);
    }

    [Fact]
    public async Task Continue_is_pressed_until_the_days_have_passed()
    {
        PressMovesTo(Status(GameAdvanceService.CanContinue, "2028-08-21"), Status(GameAdvanceService.CanContinue, "2028-08-22"));

        var advance = (await _service.AdvanceAsync(2, null, apply: true)).Value;

        Assert.Equal(AdvanceStop.DaysPassed, advance.StoppedBecause);
        Assert.Equal(2, advance.Presses);
        Assert.Equal(("2028-08-20", "2028-08-22"), (advance.StartDate, advance.EndDate));
    }

    [Fact]
    public async Task A_match_day_stops_it_for_the_user()
    {
        PressMovesTo(Status("Tactics", "2028-08-20"));

        var advance = (await _service.AdvanceAsync(7, null, apply: true)).Value;

        Assert.Equal(AdvanceStop.NeedsUser, advance.StoppedBecause);
        Assert.Equal("Tactics", advance.EndState);
        Assert.Equal(1, advance.Presses);
    }

    [Theory]
    [InlineData("AroundTheWorld")]
    [InlineData("Results")]
    [InlineData("ManagerVacancies")]
    public async Task The_other_results_after_a_match_are_pressed_past(string screen)
    {
        _status = Status(screen, "2028-08-20");
        PressMovesTo(Status(GameAdvanceService.CanContinue, "2028-08-20"), Status(GameAdvanceService.CanContinue, "2028-08-21"));

        var advance = (await _service.AdvanceAsync(1, null, apply: true)).Value;

        Assert.Equal(AdvanceStop.DaysPassed, advance.StoppedBecause);
        Assert.Equal(2, advance.Presses);
    }

    [Fact]
    public async Task Unread_messages_needing_no_answer_are_opened_and_the_game_goes_on()
    {
        _messages.Add(Message(1, "Fysiske tester"));
        _status = Status(GameAdvanceService.Messages, "2028-08-20");
        PressMovesTo(Status(GameAdvanceService.CanContinue, "2028-08-21"));

        var advance = (await _service.AdvanceAsync(1, null, apply: true)).Value;

        Assert.Equal(["Fysiske tester"], advance.MessagesRead);
        Assert.Equal(AdvanceStop.DaysPassed, advance.StoppedBecause);
    }

    [Fact]
    public async Task A_message_waiting_for_an_answer_stops_it_unopened()
    {
        _messages.Add(Message(5, "Styrets visjon"));
        _options[5] = new MessageOptions { MessageId = 5, Title = "Styrets visjon", HasRequiredAction = true, RequiredResponses = 1 };
        _status = Status(GameAdvanceService.Messages, "2028-08-20");

        var advance = (await _service.AdvanceAsync(3, null, apply: true)).Value;

        Assert.Equal(AdvanceStop.NeedsReply, advance.StoppedBecause);
        Assert.Contains("Styrets visjon", advance.Notes.Last());
        Assert.Empty(advance.MessagesRead);
        await _game.DidNotReceiveWithAnyArgs().OpenUnreadMessagesAsync(default);
    }

    [Fact]
    public async Task The_message_waited_for_stops_it_as_soon_as_it_arrives()
    {
        _messages.Add(Message(1, "Branns bud på Aalberg avslått", read: true));
        _game.PressAsync(Arg.Any<CancellationToken>()).Returns(_ =>
        {
            _messages.Add(Message(2, "KFUM Oslo godtar budet på Aalberg"));
            return _status = Status(GameAdvanceService.CanContinue, "2028-08-21");
        });

        var advance = (await _service.AdvanceAsync(7, "aalberg", apply: true)).Value;

        Assert.Equal(AdvanceStop.MessageArrived, advance.StoppedBecause);
        Assert.Equal(1, advance.Presses);
        Assert.Equal("KFUM Oslo godtar budet på Aalberg", Assert.Single(advance.NewMessages).Title);
    }

    [Fact]
    public async Task Messages_that_wont_open_stop_it_rather_than_press_on()
    {
        _status = Status(GameAdvanceService.Messages, "2028-08-20");
        PressMovesTo(Status(GameAdvanceService.Messages, "2028-08-20"));

        var advance = (await _service.AdvanceAsync(1, null, apply: true)).Value;

        Assert.Equal(AdvanceStop.Stuck, advance.StoppedBecause);
    }

    [Fact]
    public async Task A_save_the_guard_refuses_is_not_advanced()
    {
        _saveGuard.PrepareWriteAsync(Arg.Any<CancellationToken>())
            .Returns(Result.Fail<SaveClearance>(new SaveRefusedError("Not the test save.")));

        var result = await _service.AdvanceAsync(1, null, apply: true);

        Assert.True(result.HasError<SaveRefusedError>());
        await _game.DidNotReceiveWithAnyArgs().PressAsync(default);
    }

    private void PressMovesTo(params ContinueStatus[] steps)
    {
        var next = new Queue<ContinueStatus>(steps);
        _game.PressAsync(Arg.Any<CancellationToken>()).Returns(_ => _status = next.Count > 0 ? next.Dequeue() : _status);
    }

    private static ContinueStatus Status(string state, string? date)
    {
        return new ContinueStatus { State = state, Date = date };
    }

    private static InboxMessage Message(int id, string title, bool read = false)
    {
        return new InboxMessage { Id = id, Title = title, Sender = "Joacim Jonsson", Date = "2028-08-21", IsRead = read };
    }
}
