using FluentResults;
using FootballManager.Application.Interfaces;
using FootballManager.Application.ResultErrors;
using FootballManager.Application.Services;
using FootballManager.Domain.Contracts;
using FootballManager.Domain.Saves;
using NSubstitute;

namespace FootballManager.Tests;

// Bonuses and clauses in the contract on the table. Table below plays the game's list of them as it behaved on
// 09/12/2026: one added goes first with an amount of the game's own, places shift as they come and go, amounts step
// onto a grid of Kr 100 (Kr 50 000 from Kr 100 000) with presets on it, and the dropdowns' greyed-out entries say why.
public class ContractAddOnsServiceTests
{
    private const int Mellingen = 2000541585;

    private readonly IContractTalksGameClient _game = Substitute.For<IContractTalksGameClient>();
    private readonly ISaveGuard _saveGuard = Substitute.For<ISaveGuard>();
    private readonly ContractTalksService _service;
    private readonly Table _table = new();

    public ContractAddOnsServiceTests()
    {
        _game.ReadAsync(Mellingen, Arg.Any<CancellationToken>()).Returns(_ => Talks());
        _saveGuard.PrepareWriteAsync(Arg.Any<CancellationToken>())
            .Returns(Result.Ok(new SaveClearance { SaveName = "MCPFM investigation", IsTestSave = true }));

        _game.ReadAddOnsAsync(Mellingen, Arg.Any<CancellationToken>()).Returns(_ => _table.Editors());
        _game.ReadAddOnOffersAsync(Mellingen, Arg.Any<CancellationToken>()).Returns(_ => _table.Offers);
        _game.When(game => game.AddAddOnAsync(Mellingen, Arg.Any<ContractAddOnOffer>(), Arg.Any<CancellationToken>()))
            .Do(call => _table.Add(call.ArgAt<ContractAddOnOffer>(1)));
        _game.When(game => game.RemoveAddOnAsync(Mellingen, Arg.Any<ContractAddOnEditor>(), Arg.Any<CancellationToken>()))
            .Do(call => _table.Rows.RemoveAt(call.ArgAt<ContractAddOnEditor>(1).Index));
        _game.When(game => game.SetAddOnConditionAsync(
                Mellingen, Arg.Any<ContractAddOnEditor>(), Arg.Any<long>(), Arg.Any<CancellationToken>()))
            .Do(call => _table.Rows[call.ArgAt<ContractAddOnEditor>(1).Index].SetCondition(call.ArgAt<long>(2)));
        _game.When(game => game.SelectCashPresetAsync(
                Mellingen, Arg.Is<ContractCashTerm>(term => term.AddOn != null), Arg.Any<long>(), Arg.Any<CancellationToken>()))
            .Do(call => _table.Rows[call.ArgAt<ContractCashTerm>(1).AddOn!.Value].Select(call.ArgAt<long>(2)));
        _game.When(game => game.StepCashTermAsync(
                Mellingen, Arg.Is<ContractCashTerm>(term => term.AddOn != null), Arg.Any<bool>(), Arg.Any<CancellationToken>()))
            .Do(call => _table.Rows[call.ArgAt<ContractCashTerm>(1).AddOn!.Value].Step(call.ArgAt<bool>(2)));
        _game.When(game => game.SetAddOnLockAsync(
                Mellingen, Arg.Any<ContractAddOnEditor>(), Arg.Any<ContractTermLock>(), Arg.Any<CancellationToken>()))
            .Do(call => _table.Rows[call.ArgAt<ContractAddOnEditor>(1).Index].Lock = call.ArgAt<ContractTermLock>(2));

        _service = new ContractTalksService(_game, _saveGuard);
    }

    [Fact]
    public async Task A_bonus_the_talks_list_is_added_and_given_its_amount()
    {
        var change = await Apply(new ContractAddOnRequest { Name = "assistbonus", Action = "add", Amount = 20_000 });

        Assert.Equal(("Assistbonus", null, "add, 20000", "Kr 20000", true),
            (change.Term, change.Before, change.Requested, change.After, change.Reached));
        Assert.Equal(("Assistbonus", 20_000L), (_table.Rows[0].Name, _table.Rows[0].Amount));
    }

    [Fact]
    public async Task A_bonus_added_without_an_amount_keeps_the_games_own()
    {
        var change = await Apply(new ContractAddOnRequest { Name = "Assistbonus", Action = "add" });

        Assert.Equal(("Kr 29000", true), (change.After, change.Reached));
        await _game.DidNotReceiveWithAnyArgs().StepCashTermAsync(default, default!, default);
    }

    [Fact]
    public async Task A_groups_entry_is_added_by_the_group_and_the_entry_as_condition()
    {
        var change = await Apply(new ContractAddOnRequest { Name = "Lønn etter antall ligakamper", Action = "add", Condition = "15 kamper" });

        Assert.Equal(("Lønn etter antall ligakamper: 15 kamper", "add", true), (change.Term, change.Requested, change.Reached));
        Assert.Equal(("Lønn etter antall ligakamper", "15 kamper"), (_table.Rows[0].Name, _table.Rows[0].Condition));
        await _game.DidNotReceiveWithAnyArgs().SetAddOnConditionAsync(default, default!, default);
    }

    [Fact]
    public async Task A_clause_added_is_given_its_condition_once_it_is_in()
    {
        _table.Rows.RemoveAt(3);

        var change = await Apply(new ContractAddOnRequest { Name = "Årlig lønnsøkning", Action = "add", Condition = "15 %" });

        Assert.Equal(("add, 15 %", "15 %", true), (change.Requested, change.After, change.Reached));
        Assert.Equal("15 %", _table.Rows[0].Condition);
    }

    [Fact]
    public async Task A_bonus_is_removed()
    {
        var change = await Apply(new ContractAddOnRequest { Name = "Rent bur-bonus", Action = "remove" });

        Assert.Equal(("Kr 1100", "remove", null, true), (change.Before, change.Requested, change.After, change.Reached));
        Assert.DoesNotContain(_table.Rows, row => row.Name == "Rent bur-bonus");
    }

    [Fact]
    public async Task An_amount_is_reached_by_the_games_steps()
    {
        var change = await Apply(new ContractAddOnRequest { Name = "Kampbonus", Amount = 1_800 });

        Assert.Equal(("Kr 4600", "1800", "Kr 1800", true), (change.Before, change.Requested, change.After, change.Reached));
    }

    [Fact]
    public async Task A_condition_is_set_by_its_number()
    {
        var change = await Apply(new ContractAddOnRequest { Name = "Årlig lønnsøkning", Condition = "15" });

        Assert.Equal(("10 %", "15 %", "15 %", true), (change.Before, change.Requested, change.After, change.Reached));
        await _game.Received(1).SetAddOnConditionAsync(Mellingen, Arg.Any<ContractAddOnEditor>(), 15, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Two_with_one_name_are_told_apart_by_their_condition()
    {
        var refused = await _service.SetTermsAsync(Mellingen, Request(
            new ContractAddOnRequest { Name = "Lønn etter antall ligakamper", Amount = 800_000 }), apply: true);

        Assert.Contains("'Lønn etter antall ligakamper: 20 kamper'", Message(refused), StringComparison.Ordinal);

        var change = await Apply(new ContractAddOnRequest { Name = "Lønn etter antall ligakamper: 20 kamper", Amount = 800_000 });

        Assert.Equal(("Lønn etter antall ligakamper: 20 kamper", "20 kamper, Kr 800000"), (change.Term, change.After));
        Assert.Equal((485_000L, 800_000L), (_table.Rows[4].Amount, _table.Rows[5].Amount));
    }

    [Fact]
    public async Task A_step_back_past_an_amount_off_the_games_steps_goes_forward_again()
    {
        _table.Rows[5].Amount = 765_000;

        var change = await Apply(new ContractAddOnRequest { Name = "Lønn etter antall ligakamper: 20 kamper", Amount = 780_000 });

        Assert.Equal(("20 kamper, Kr 800000", false), (change.After, change.Reached));
        Assert.Contains("nearest", change.Note, StringComparison.Ordinal);
        await _game.Received(2).StepCashTermAsync(Mellingen, Arg.Any<ContractCashTerm>(), true, Arg.Any<CancellationToken>());
        await _game.Received(1).StepCashTermAsync(Mellingen, Arg.Any<ContractCashTerm>(), false, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_preset_nearer_than_where_the_steps_end_is_taken_after_them()
    {
        // As the game had it: steps on Kr 730 000, 780 000 and so on, and a preset off them.
        _table.Rows[5].Amount = 780_000;
        _table.Rows[5].Offset = 30_000;
        _table.Rows[5].ExtraPresets = [new ContractCashPreset { Value = 74_500, Shown = "Kr 745 000 p/å", Amount = 745_000 }];

        var change = await Apply(new ContractAddOnRequest { Name = "Lønn etter antall ligakamper: 20 kamper", Amount = 760_000 });

        Assert.Equal(("20 kamper, Kr 745000", false), (change.After, change.Reached));
        await _game.Received(2).SelectCashPresetAsync(Mellingen, Arg.Any<ContractCashTerm>(), 74_500, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Each_is_found_again_after_the_places_shift()
    {
        var change = (await _service.SetTermsAsync(Mellingen, Request(
            new ContractAddOnRequest { Name = "Kampbonus", Action = "remove" },
            new ContractAddOnRequest { Name = "Ubenyttet innbytter-bonus", Amount = 1_500 }), apply: true)).Value;

        Assert.All(change.Changes, item => Assert.True(item.Reached));
        Assert.Equal((1_100L, 1_500L), (_table.Rows[0].Amount, _table.Rows[1].Amount));
    }

    [Fact]
    public async Task One_not_in_the_contract_is_refused_naming_those_that_are()
    {
        var result = await _service.SetTermsAsync(Mellingen, Request(
            new ContractAddOnRequest { Name = "Kampbonus", Amount = 1_800 },
            new ContractAddOnRequest { Name = "Assistbonus", Amount = 5_000 }), apply: true);

        Assert.Contains("no 'Assistbonus'", Message(result), StringComparison.Ordinal);
        Assert.Contains("'Kampbonus'", Message(result), StringComparison.Ordinal);
        await NothingWritten();
    }

    [Fact]
    public async Task One_the_game_greys_out_is_not_added_and_its_reason_given()
    {
        var result = await _service.SetTermsAsync(Mellingen, Request(
            new ContractAddOnRequest { Name = "Kampbonus", Action = "add" }), apply: true);

        Assert.Contains("allerede inkludert i kontrakten. Nothing", Message(result), StringComparison.Ordinal);
        await NothingWritten();
    }

    [Fact]
    public async Task A_condition_the_game_doesnt_offer_is_refused_naming_those_it_does()
    {
        var result = await _service.SetTermsAsync(Mellingen, Request(
            new ContractAddOnRequest { Name = "Årlig lønnsøkning", Condition = "12 %" }), apply: true);

        Assert.Contains("'5 %', '10 %', '15 %'", Message(result), StringComparison.Ordinal);
        await NothingWritten();
    }

    [Fact]
    public async Task An_amount_for_one_without_an_amount_is_refused()
    {
        var result = await _service.SetTermsAsync(Mellingen, Request(
            new ContractAddOnRequest { Name = "Årlig lønnsøkning", Amount = 5 }), apply: true);

        Assert.Contains("has no amount (it is 10 %)", Message(result), StringComparison.Ordinal);
        await NothingWritten();
    }

    [Theory]
    [InlineData("remove", 100L, null, "give it no amount")]
    [InlineData("swap", null, null, "add, remove or change")]
    [InlineData(null, null, " ", "give the amount, condition or lock")]
    public async Task A_request_that_says_nothing_clear_is_refused(string? action, long? amount, string? condition, string reason)
    {
        var result = await _service.SetTermsAsync(Mellingen, Request(
            new ContractAddOnRequest { Name = "Kampbonus", Action = action, Amount = amount, Condition = condition }), apply: true);

        Assert.Contains(reason, Message(result), StringComparison.Ordinal);
        await NothingWritten();
    }

    [Fact]
    public async Task A_dry_run_plans_them_and_writes_nothing()
    {
        var change = (await _service.SetTermsAsync(Mellingen, Request(
            new ContractAddOnRequest { Name = "Assistbonus", Action = "add", Amount = 20_000 },
            new ContractAddOnRequest { Name = "Rent bur-bonus", Action = "remove" }), apply: false)).Value;

        Assert.Equal([("Assistbonus", "add, 20000"), ("Rent bur-bonus", "remove")],
            change.Changes.Select(item => (item.Term, item.Requested)));
        await NothingWritten();
    }

    [Fact]
    public async Task A_bonus_is_locked_where_it_is()
    {
        var change = await Apply(new ContractAddOnRequest { Name = "Rent bur-bonus", Lock = ContractTermLock.NotNegotiable });

        Assert.Equal(("Kr 1100", "NotNegotiable", "Kr 1100, NotNegotiable", true),
            (change.Before, change.Requested, change.After, change.Reached));
        Assert.Equal(ContractTermLock.NotNegotiable, _table.Rows[1].Lock);
    }

    [Fact]
    public async Task A_bonus_added_with_a_lock_gets_it_once_it_is_in()
    {
        var change = await Apply(new ContractAddOnRequest { Name = "Assistbonus", Action = "add", Lock = ContractTermLock.PartlyNegotiable });

        Assert.Equal(("add, PartlyNegotiable", true), (change.Requested, change.Reached));
        Assert.Equal(("Assistbonus", ContractTermLock.PartlyNegotiable), (_table.Rows[0].Name, _table.Rows[0].Lock));
    }

    [Fact]
    public async Task A_bonus_to_be_removed_takes_no_lock()
    {
        var result = await _service.SetTermsAsync(Mellingen,
            Request(new ContractAddOnRequest { Name = "Kampbonus", Action = "remove", Lock = ContractTermLock.NotNegotiable }), apply: true);

        Assert.Contains("no amount, condition or lock", Message(result), StringComparison.Ordinal);
        await NothingWritten();
    }

    private async Task<ContractTermChange> Apply(ContractAddOnRequest addOn)
    {
        var result = await _service.SetTermsAsync(Mellingen, Request(addOn), apply: true);
        Assert.True(result.IsSuccess, string.Join("; ", result.Errors.Select(error => error.Message)));
        return Assert.Single(result.Value.Changes);
    }

    private static ContractTermsRequest Request(params ContractAddOnRequest[] addOns)
    {
        return new ContractTermsRequest { AddOns = [.. addOns] };
    }

    private async Task NothingWritten()
    {
        await _game.DidNotReceiveWithAnyArgs().AddAddOnAsync(default, default!);
        await _game.DidNotReceiveWithAnyArgs().RemoveAddOnAsync(default, default!);
        await _game.DidNotReceiveWithAnyArgs().SetAddOnConditionAsync(default, default!, default);
        await _game.DidNotReceiveWithAnyArgs().SelectCashPresetAsync(default, default!, default);
        await _game.DidNotReceiveWithAnyArgs().StepCashTermAsync(default, default!, default);
    }

    private static string Message<T>(Result<T> result)
    {
        return Assert.Single(Assert.Single(result.Errors.OfType<ValidationError>()).ErrorMessages);
    }

    private static ContractTalks Talks()
    {
        return new ContractTalks
        {
            PlayerId = Mellingen,
            Name = "Torjus Østervold Mellingen",
            RequiresPromises = true,
            PromisesAgreed = true,
            Willing = true,
            ContractAgent = new ContractTalksAgent { Lines = [new ContractTalksLine { Text = "Her er min klients åpningskrav:" }] },
            Terms = new ContractTerms { Wage = "Kr 315 000 p/å", Length = "2 år (Sep 2028 - Des 2030)" }
        };
    }

    // Mellingen's bonuses and clauses as they stood, and what the dropdowns offered.
    private sealed class Table
    {
        private static readonly long[] Percentages = [5, 10, 15, 20];

        public List<Row> Rows { get; } =
        [
            new("Kampbonus", null, 4_600),
            new("Rent bur-bonus", null, 1_100),
            new("Ubenyttet innbytter-bonus", null, 1_200),
            new("Årlig lønnsøkning", "10 %", null, Percentages),
            new("Lønn etter antall ligakamper", "10 kamper", 485_000),
            new("Lønn etter antall ligakamper", "20 kamper", 750_000)
        ];

        public List<ContractAddOnOffer> Offers { get; } =
        [
            new() { Label = "Kampbonus", Disabled = true, Hint = "Denne klausulen er allerede inkludert i kontrakten" },
            new() { Label = "Assistbonus" },
            new() { Label = "Årlig lønnsøkning", IsClause = true },
            new() { Label = "Lønn etter antall ligakamper: 15 kamper", IsClause = true }
        ];

        public List<ContractAddOnEditor> Editors()
        {
            return Rows.Select((row, index) => row.Editor(index)).ToList();
        }

        public void Add(ContractAddOnOffer offer)
        {
            var (name, condition) = offer.Label.Split(": ") is [var group, var entry] ? (group, entry) : (offer.Label, null);
            Rows.Insert(0, name == "Årlig lønnsøkning"
                ? new Row(name, "10 %", null, Percentages)
                : new Row(name, condition, name == "Assistbonus" ? 29_000 : 535_000));
        }
    }

    private sealed class Row(string name, string? condition, long? amount, long[]? conditions = null)
    {
        public string Name => name;
        public string? Condition { get; private set; } = condition;
        public long Amount { get; set; } = amount ?? 0;
        public List<ContractCashPreset> ExtraPresets { get; set; } = [];
        public ContractTermLock Lock { get; set; }

        // Where the steps from Kr 100 000 stand on their grid of Kr 50 000.
        public long Offset { get; set; }

        public void Select(long preset)
        {
            Amount = (long)Math.Round(preset * 10 / 100.0) * 100;
        }

        // Onto the next point of the grid, as the game's + and - land on its steps from an amount off them.
        public void Step(bool raise)
        {
            var step = StepAt(raise ? Amount : Amount - 1);
            var offset = step == 50_000 ? Offset : 0;
            var at = Amount - offset;
            Amount = offset + (raise ? (at / step + 1) * step : ((at + step - 1) / step - 1) * step);
        }

        private static long StepAt(long amount)
        {
            return amount >= 100_000 ? 50_000 : 100;
        }

        public void SetCondition(long value)
        {
            Condition = $"{value} %";
        }

        public ContractAddOnEditor Editor(int index)
        {
            return new ContractAddOnEditor
            {
                Index = index,
                Name = name,
                Condition = Condition,
                CanBeRemoved = true,
                Cash = amount is null
                    ? null
                    : new ContractCashTerm
                    {
                        Kind = ContractCashTermKind.AddOn,
                        AddOn = index,
                        Value = Amount / 10,
                        Amount = Amount,
                        Shown = $"Kr {Amount}",
                        CanRaise = true,
                        CanLower = Amount > 0,
                        Editable = true,
                        Presets = [new ContractCashPreset { Value = 1 }, new ContractCashPreset { Value = 371 }, .. ExtraPresets]
                    },
                Conditions = (conditions ?? []).Select(value => new ContractAddOnCondition { Value = value, Shown = $"{value} %" }).ToList(),
                Lock = new ContractLock
                {
                    Current = Lock,
                    Allowed = [ContractTermLock.Negotiable, ContractTermLock.PartlyNegotiable, ContractTermLock.NotNegotiable]
                }
            };
        }
    }
}
