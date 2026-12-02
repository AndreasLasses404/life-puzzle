using LifePuzzle.Application.Common;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Application.Services.UpdateMonthEntry;
using LifePuzzle.Contracts.Entries;
using LifePuzzle.Domain.Entries;
using LifePuzzle.Domain.Months;
using Moq;

namespace LifePuzzle.UnitTests.Application.Services;

public class UpdateMonthEntryServiceTests
{
    private readonly Mock<IMonthRepository> _monthRepository = new();
    private readonly Mock<IMonthEntryRepository> _entryRepository = new();
    private readonly UpdateMonthEntryService _service;
    private readonly Guid _householdId = Guid.NewGuid();
    private readonly Guid _a = Guid.NewGuid();
    private readonly Month _month;
    private readonly MonthEntry _entry;

    public UpdateMonthEntryServiceTests()
    {
        _service = new UpdateMonthEntryService(_monthRepository.Object, _entryRepository.Object);
        _month = Month.Create(_householdId, 2026, 12, 0m, [_a]);
        _entry = MonthEntry.Create(_month.Id, EntryKind.Income, _a, "Salary", 1000m);
        _monthRepository.Setup(r => r.GetAsync(_householdId, _month.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_month);
        _entryRepository.Setup(r => r.GetAsync(_month.Id, EntryKind.Income, _entry.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_entry);
    }

    [Fact]
    public async Task ExecuteAsync_MoveToNonParticipant_ReturnsValidationError()
    {
        var result = await _service.ExecuteAsync(Command(_entry.Id, Guid.NewGuid()), CancellationToken.None);

        Assert.Equal("Entry.MemberNotParticipant", result.Error!.Code);
        Assert.Equal(_a, _entry.MemberId);
        _entryRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_EntryMissing_ReturnsIncomeNotFound()
    {
        var result = await _service.ExecuteAsync(Command(Guid.NewGuid(), _a), CancellationToken.None);

        Assert.Equal("Income.NotFound", result.Error!.Code);
    }

    [Fact]
    public async Task ExecuteAsync_Valid_UpdatesAndSaves()
    {
        var result = await _service.ExecuteAsync(Command(_entry.Id, _a), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2000m, _entry.Amount);
        _entryRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    private UpdateMonthEntryCommand Command(Guid entryId, Guid memberId) =>
        new(
            new MonthEntryKey(new MonthEntryScope(_householdId, _month.Id, EntryKind.Income), entryId),
            new UpdateMonthEntryRequest { MemberId = memberId, Description = "Salary", Amount = 2000m });
}
