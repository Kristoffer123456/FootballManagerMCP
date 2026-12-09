using FluentResults;
using FootballManager.Application.Interfaces;
using FootballManager.Application.ResultErrors;
using FootballManager.Application.Services;
using FootballManager.Domain.Contracts;
using FootballManager.Domain.Saves;
using NSubstitute;

namespace FootballManager.Tests;

// Changing the contract on the table: the game's editors are played by Editor below, which steps as the game was seen
// to on 09/12/2026 (a wage by Kr 5 000 below Kr 1 mill, by Kr 250 000 above).
public class ContractTermsServiceTests
{
    private const int Mellingen = 2000541585;

    private readonly IContractTalksGameClient _game = Substitute.For<IContractTalksGameClient>();
    private readonly ISaveGuard _saveGuard = Substitute.For<ISaveGuard>();
    private readonly ContractTalksService _service;
    private readonly Editor _wage = new(ContractCashTermKind.Wage, 370_000, rate: 650, amount => amount < 1_000_000 ? 5_000 : 250_000,
        presets: [100, 170, 312, 567, 900, 1894, 7104], max: 6_000_000);
    private readonly Editor _agentFee = new(ContractCashTermKind.AgentFee, 0, rate: 12.5, _ => 250,
        presets: [0, 150, 300, 450, 600], max: 24_000);
    private ContractTalks _talks = Talks();

    public ContractTermsServiceTests()
    {
        _game.ReadAsync(Mellingen, Arg.Any<CancellationToken>()).Returns(_ => _talks);
        _saveGuard.PrepareWriteAsync(Arg.Any<CancellationToken>())
            .Returns(Result.Ok(new SaveClearance { SaveName = "MCPFM investigation", IsTestSave = true }));

        foreach (var editor in new[] { _wage, _agentFee })
        {
            _game.ReadCashTermAsync(Mellingen, editor.Kind, Arg.Any<CancellationToken>()).Returns(_ => editor.Term());
            _game.When(game => game.SelectCashPresetAsync(
                    Mellingen, Arg.Is<ContractCashTerm>(term => term.Kind == editor.Kind), Arg.Any<long>(), Arg.Any<CancellationToken>()))
                .Do(call => editor.Select(call.ArgAt<long>(2)));
            _game.When(game => game.StepCashTermAsync(
                    Mellingen, Arg.Is<ContractCashTerm>(term => term.Kind == editor.Kind), Arg.Any<bool>(), Arg.Any<CancellationToken>()))
                .Do(call => editor.Step(call.ArgAt<bool>(2)));
        }

        _service = new ContractTalksService(_game, _saveGuard);
    }

    [Fact]
    public async Task Talks_still_at_the_promises_are_not_changed()
    {
        _talks.PromisesAgreed = false;

        var result = await _service.SetTermsAsync(Mellingen, new ContractTermsRequest { Wage = 340_000 }, apply: true);

        Assert.Contains("Promises stage", Message(result), StringComparison.Ordinal);
        await NothingWritten();
    }

    [Fact]
    public async Task A_contract_no_talks_are_under_way_on_is_not_changed()
    {
        _talks.PromisesAgreed = false;
        _talks.RequiresPromises = false;

        var result = await _service.SetTermsAsync(Mellingen, new ContractTermsRequest { Wage = 340_000 }, apply: true);

        Assert.Contains("No talks", Message(result), StringComparison.Ordinal);
        await NothingWritten();
    }

    [Fact]
    public async Task Asking_for_no_term_is_refused()
    {
        var result = await _service.SetTermsAsync(Mellingen, new ContractTermsRequest { Length = " " }, apply: true);

        Assert.Contains("at least one term", Message(result), StringComparison.Ordinal);
        await NothingWritten();
    }

    [Fact]
    public async Task A_length_the_talks_dont_offer_is_refused_naming_those_they_do()
    {
        var result = await _service.SetTermsAsync(Mellingen, new ContractTermsRequest { Length = "5 år" }, apply: true);

        Assert.Contains("'4 år (Sep 2028 - Des 2032)'", Message(result), StringComparison.Ordinal);
        await NothingWritten();
    }

    [Fact]
    public async Task A_dry_run_plans_the_changes_and_writes_nothing()
    {
        var change = (await _service.SetTermsAsync(
            Mellingen, new ContractTermsRequest { Wage = 340_000, Length = "4 år" }, apply: false)).Value;

        Assert.False(change.Applied);
        Assert.Equal(
            [("length", "4 år (Sep 2028 - Des 2032)"), ("wage", "340000")],
            change.Changes.Select(item => (item.Term, item.Requested)));
        await _saveGuard.DidNotReceiveWithAnyArgs().PrepareWriteAsync(default);
        await NothingWritten();
    }

    [Fact]
    public async Task A_wage_on_the_games_steps_is_reached_step_by_step()
    {
        var change = (await _service.SetTermsAsync(Mellingen, new ContractTermsRequest { Wage = 340_000 }, apply: true)).Value;

        var wage = Assert.Single(change.Changes);
        Assert.Equal(("Kr 370000", "Kr 340000", true), (wage.Before, wage.After, wage.Reached));
        Assert.Equal(6, _wage.Lowered);
        Assert.True(change.Applied);
    }

    [Fact]
    public async Task A_wage_far_off_starts_from_the_nearest_preset()
    {
        var change = (await _service.SetTermsAsync(Mellingen, new ContractTermsRequest { Wage = 5_000_000 }, apply: true)).Value;

        Assert.Equal([7104], _wage.Selected);
        Assert.Equal(("Kr 5000000", true), (change.Changes[0].After, change.Changes[0].Reached));
        Assert.Equal(2, _wage.Raised);
    }

    [Fact]
    public async Task A_wage_between_steps_ends_at_the_nearer_one_past_it()
    {
        var change = (await _service.SetTermsAsync(Mellingen, new ContractTermsRequest { Wage = 4_900_000 }, apply: true)).Value;

        Assert.Equal(("Kr 5000000", false), (change.Changes[0].After, change.Changes[0].Reached));
        Assert.Contains("nearest", change.Changes[0].Note, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_wage_between_steps_goes_back_to_the_nearer_one_before_it()
    {
        var change = (await _service.SetTermsAsync(Mellingen, new ContractTermsRequest { Wage = 4_800_000 }, apply: true)).Value;

        Assert.Equal("Kr 4750000", change.Changes[0].After);
        Assert.Equal(1, _wage.Lowered);
    }

    [Fact]
    public async Task A_wage_past_what_the_game_allows_stops_at_its_highest()
    {
        var change = (await _service.SetTermsAsync(Mellingen, new ContractTermsRequest { Wage = 9_000_000 }, apply: true)).Value;

        Assert.Equal("Kr 6000000", change.Changes[0].After);
        Assert.Contains("as high as the game", change.Changes[0].Note, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_amount_from_zero_starts_from_the_lowest_preset_above_it()
    {
        var change = (await _service.SetTermsAsync(Mellingen, new ContractTermsRequest { AgentFee = 7_500 }, apply: true)).Value;

        Assert.Equal(150, _agentFee.Selected[0]);
        Assert.Equal(("agentFee", "Kr 0", "Kr 7500", true),
            (change.Changes[0].Term, change.Changes[0].Before, change.Changes[0].After, change.Changes[0].Reached));
    }

    [Fact]
    public async Task A_term_the_game_greys_out_is_left_as_it_is()
    {
        _wage.Editable = false;

        var change = (await _service.SetTermsAsync(Mellingen, new ContractTermsRequest { Wage = 340_000 }, apply: true)).Value;

        Assert.Equal(("Kr 370000", false), (change.Changes[0].After, change.Changes[0].Reached));
        Assert.Contains("doesn't let it be changed", change.Changes[0].Note, StringComparison.Ordinal);
        Assert.Equal((0, 0), (_wage.Raised, _wage.Lowered));
    }

    [Fact]
    public async Task A_length_is_set_by_its_start_and_read_back()
    {
        _game.SetLengthAsync(Mellingen, "4 år (Sep 2028 - Des 2032)", Arg.Any<CancellationToken>()).Returns(_ =>
        {
            _talks = Talks();
            _talks.Terms!.Length = "4 år (Sep 2028 - Des 2032)";
            return true;
        });

        var change = (await _service.SetTermsAsync(Mellingen, new ContractTermsRequest { Length = "4 ÅR" }, apply: true)).Value;

        var length = Assert.Single(change.Changes);
        Assert.Equal(("2 år (Sep 2028 - Des 2030)", "4 år (Sep 2028 - Des 2032)", true), (length.Before, length.After, length.Reached));
        Assert.Equal("4 år (Sep 2028 - Des 2032)", change.Talks!.Terms!.Length);
    }

    [Fact]
    public async Task A_save_the_guard_refuses_is_not_touched()
    {
        _saveGuard.PrepareWriteAsync(Arg.Any<CancellationToken>())
            .Returns(Result.Fail<SaveClearance>(new SaveRefusedError("Real save.")));

        var result = await _service.SetTermsAsync(Mellingen, new ContractTermsRequest { Wage = 340_000 }, apply: true);

        Assert.True(result.HasError<SaveRefusedError>());
        await NothingWritten();
    }

    [Fact]
    public async Task A_contract_button_is_not_pressed_when_the_open_talks_hold_other_terms()
    {
        _game.OpenAsync(Mellingen, Arg.Any<CancellationToken>()).Returns(_ =>
        {
            _talks = Talks();
            _talks.Terms!.Wage = "Kr 400 000 p/å";
            return true;
        });

        var result = await _service.PressAsync(
            Mellingen, "Sluttfør avtale", apply: true, "Kr 370 000 p/å", "2 år (Sep 2028 - Des 2030)");

        Assert.Contains("other terms", Message(result), StringComparison.Ordinal);
        await _game.DidNotReceiveWithAnyArgs().PressAsync(default!);
        await _game.Received(1).CloseAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_lock_is_set_on_the_wage_and_read_back()
    {
        var wageLock = new ContractLock
        {
            Current = ContractTermLock.Negotiable,
            Allowed = [ContractTermLock.Negotiable, ContractTermLock.PartlyNegotiable, ContractTermLock.NotNegotiable]
        };
        _game.ReadLockAsync(Mellingen, ContractMainTerm.Wage, Arg.Any<CancellationToken>()).Returns(_ => wageLock);
        _game.When(game => game.SetLockAsync(Mellingen, ContractMainTerm.Wage, Arg.Any<ContractTermLock>(), Arg.Any<CancellationToken>()))
            .Do(call => wageLock = new ContractLock { Current = call.ArgAt<ContractTermLock>(2), Allowed = wageLock.Allowed });

        var result = await _service.SetTermsAsync(Mellingen,
            new ContractTermsRequest { Locks = { [ContractMainTerm.Wage] = ContractTermLock.NotNegotiable } }, apply: true);

        var change = Assert.Single(result.Value.Changes);
        Assert.Equal(("wageLock", "Negotiable", "NotNegotiable", "NotNegotiable", true),
            (change.Term, change.Before, change.Requested, change.After, change.Reached));
    }

    [Fact]
    public async Task A_lock_the_game_doesnt_offer_for_the_term_is_refused()
    {
        _game.ReadLockAsync(Mellingen, ContractMainTerm.Length, Arg.Any<CancellationToken>()).Returns(new ContractLock
        {
            Current = ContractTermLock.Negotiable, Allowed = [ContractTermLock.Negotiable, ContractTermLock.NotNegotiable]
        });

        var result = await _service.SetTermsAsync(Mellingen,
            new ContractTermsRequest { Locks = { [ContractMainTerm.Length] = ContractTermLock.PartlyNegotiable } }, apply: true);

        Assert.Contains("offers Negotiable, NotNegotiable", Message(result), StringComparison.Ordinal);
        await _game.DidNotReceiveWithAnyArgs().SetLockAsync(default, default, default);
    }

    private async Task NothingWritten()
    {
        await _game.DidNotReceiveWithAnyArgs().SelectCashPresetAsync(default, default!, default);
        await _game.DidNotReceiveWithAnyArgs().StepCashTermAsync(default, default!, default);
        await _game.DidNotReceiveWithAnyArgs().SetLengthAsync(default, default!);
    }

    private static string Message<T>(Result<T> result)
    {
        return Assert.Single(Assert.Single(result.Errors.OfType<ValidationError>()).ErrorMessages);
    }

    // Talks under way at the contract stage, the promises agreed.
    private static ContractTalks Talks()
    {
        return new ContractTalks
        {
            PlayerId = Mellingen,
            Name = "Torjus Østervold Mellingen",
            RequiresPromises = true,
            PromisesAgreed = true,
            Willing = true,
            ContractAgent = new ContractTalksAgent
            {
                Lines = [new ContractTalksLine { Text = "Her er min klients åpningskrav:" }],
                Actions = [new ContractTalksAction { Title = "Sluttfør avtale", Enabled = true }]
            },
            Terms = new ContractTerms
            {
                Wage = "Kr 370 000 p/å",
                Length = "2 år (Sep 2028 - Des 2030)",
                LengthOptions =
                [
                    "1 år (Sep 2028 - Des 2029)", "2 år (Sep 2028 - Des 2030)", "3 år (Sep 2028 - Des 2031)",
                    "4 år (Sep 2028 - Des 2032)"
                ]
            }
        };
    }

    // A money term's editor: presets in the game's unit, landing on its steps' grid, and + and - by steps that may grow
    // with the amount, up to a highest.
    private sealed class Editor(
        ContractCashTermKind kind, long amount, double rate, Func<long, long> stepAt, long[] presets, long max)
    {
        private long _amount = amount;

        public ContractCashTermKind Kind => kind;
        public bool Editable { get; set; } = true;
        public List<long> Selected { get; } = [];
        public int Raised { get; private set; }
        public int Lowered { get; private set; }

        public ContractCashTerm Term()
        {
            return new ContractCashTerm
            {
                Kind = kind,
                Identifier = 8,
                Value = (long)Math.Round(_amount / rate),
                Amount = _amount,
                Shown = $"Kr {_amount}",
                CanRaise = _amount < max,
                CanLower = _amount > 0,
                Editable = Editable,
                Presets = presets.Select(value => new ContractCashPreset { Value = value }).ToList()
            };
        }

        public void Select(long preset)
        {
            Selected.Add(preset);
            var step = stepAt((long)(preset * rate));
            _amount = (long)Math.Round(preset * rate / step) * step;
        }

        public void Step(bool raise)
        {
            if (raise)
            {
                Raised++;
                _amount = Math.Min(max, _amount + stepAt(_amount));
            }
            else
            {
                Lowered++;
                _amount = Math.Max(0, _amount - stepAt(_amount - 1));
            }
        }
    }
}
