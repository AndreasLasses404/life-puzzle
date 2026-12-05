using LifePuzzle.Application.Common;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Application.Services.UpdateMonth;
using LifePuzzle.Contracts.Months;
using LifePuzzle.Domain.Months;
using Moq;

namespace LifePuzzle.UnitTests.Application.Services;

public class UpdateMonthServiceTests
{
    private readonly Mock<IMonthRepository> _monthRepository = new();
    private readonly Mock<IMemberRepository> _memberRepository = new();
    private readonly Mock<IMonthEntryRepository> _entryRepository = new();
    private readonly UpdateMonthService _service;
    private readonly Guid _householdId = Guid.NewGuid();
    private readonly Guid _a = Guid.NewGuid();
    private readonly Guid _b = Guid.NewGuid();
    private readonly Month _month;

    public UpdateMonthServiceTests()
    {
        _service = new UpdateMonthService(_monthRepository.Object, _memberRepository.Object, _entryRepository.Object);
        _month = Month.Create(_householdId, 2026, 12, 8000m, [_a, _b]);
        _monthRepository.Setup(r => r.GetAsync(_householdId, _month.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_month);
        _memberRepository.Setup(r => r.GetIdsAsync(_householdId, It.IsAny<CancellationToken>())).ReturnsAsync([_a, _b]);
        _entryRepository.Setup(r => r.GetMemberIdsWithEntriesAsync(_month.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HashSet<Guid>());
    }

    [Fact]
    public async Task ExecuteAsync_RemovingParticipantWithEntries_ReturnsConflict()
    {
        _entryRepository.Setup(r => r.GetMemberIdsWithEntriesAsync(_month.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HashSet<Guid> { _b });

        var result = await _service.ExecuteAsync(Command(5000m, [_a]), CancellationToken.None);

        Assert.Equal("Month.ParticipantHasEntries", result.Error!.Code);
        _monthRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_WithEmptyParticipants_ReturnsInvalidParticipants()
    {
        var result = await _service.ExecuteAsync(Command(5000m, []), CancellationToken.None);

        Assert.Equal("Month.InvalidParticipants", result.Error!.Code);
    }

    [Fact]
    public async Task ExecuteAsync_Valid_UpdatesAndSaves()
    {
        var result = await _service.ExecuteAsync(Command(5000m, [_a]), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(5000m, _month.FoodBudget);
        Assert.Equal([_a], _month.ParticipantIds);
        _monthRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_NewMonth_BecomesOpen()
    {
        await _service.ExecuteAsync(Command(5000m, [_a]), CancellationToken.None);

        Assert.Equal(MonthStatus.Open, _month.Status);
    }

    [Fact]
    public async Task ExecuteAsync_OpenMonth_StaysOpen()
    {
        _month.MarkEdited();

        var result = await _service.ExecuteAsync(Command(5000m, [_a]), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(MonthStatus.Open, _month.Status);
    }

    [Fact]
    public async Task ExecuteAsync_SettledMonth_ReturnsConflictAndChangesNothing()
    {
        _month.Settle(DateTimeOffset.UtcNow);

        var result = await _service.ExecuteAsync(Command(5000m, [_a]), CancellationToken.None);

        Assert.Equal("Month.Settled", result.Error!.Code);
        Assert.Equal(8000m, _month.FoodBudget);
        Assert.Equal([_a, _b], _month.ParticipantIds);
        _monthRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_MonthMissing_ReturnsNotFound()
    {
        var command = new UpdateMonthCommand(new MonthKey(_householdId, Guid.NewGuid()), new UpdateMonthRequest { FoodBudget = 1m, ParticipantIds = [_a] });

        var result = await _service.ExecuteAsync(command, CancellationToken.None);

        Assert.Equal("Month.NotFound", result.Error!.Code);
    }

    private UpdateMonthCommand Command(decimal foodBudget, List<Guid> participantIds) =>
        new(new MonthKey(_householdId, _month.Id), new UpdateMonthRequest { FoodBudget = foodBudget, ParticipantIds = participantIds });
}
