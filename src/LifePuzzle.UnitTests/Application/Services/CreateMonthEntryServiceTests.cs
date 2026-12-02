using LifePuzzle.Application.Common;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Application.Services.CreateMonthEntry;
using LifePuzzle.Contracts.Entries;
using LifePuzzle.Domain.Entries;
using LifePuzzle.Domain.Months;
using Moq;

namespace LifePuzzle.UnitTests.Application.Services;

public class CreateMonthEntryServiceTests
{
    private readonly Mock<IMonthRepository> _monthRepository = new();
    private readonly Mock<IMonthEntryRepository> _entryRepository = new();
    private readonly CreateMonthEntryService _service;
    private readonly Guid _householdId = Guid.NewGuid();
    private readonly Guid _a = Guid.NewGuid();
    private readonly Month _month;

    public CreateMonthEntryServiceTests()
    {
        _service = new CreateMonthEntryService(_monthRepository.Object, _entryRepository.Object);
        _month = Month.Create(_householdId, 2026, 12, 0m, [_a]);
        _monthRepository.Setup(r => r.GetAsync(_householdId, _month.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_month);
    }

    [Fact]
    public async Task ExecuteAsync_MemberNotParticipant_ReturnsValidationError()
    {
        var result = await _service.ExecuteAsync(Command(EntryKind.Income, Guid.NewGuid()), CancellationToken.None);

        Assert.Equal("Entry.MemberNotParticipant", result.Error!.Code);
        _entryRepository.Verify(r => r.Add(It.IsAny<MonthEntry>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_MonthMissing_ReturnsNotFound()
    {
        var command = new CreateMonthEntryCommand(
            new MonthEntryScope(_householdId, Guid.NewGuid(), EntryKind.Income),
            new CreateMonthEntryRequest { MemberId = _a, Description = "Salary", Amount = 1m });

        var result = await _service.ExecuteAsync(command, CancellationToken.None);

        Assert.Equal("Month.NotFound", result.Error!.Code);
    }

    [Fact]
    public async Task ExecuteAsync_Valid_AddsEntryWithKind()
    {
        MonthEntry? added = null;
        _entryRepository.Setup(r => r.Add(It.IsAny<MonthEntry>())).Callback<MonthEntry>(e => added = e);

        var result = await _service.ExecuteAsync(Command(EntryKind.Expense, _a), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(EntryKind.Expense, added!.Kind);
        Assert.Equal(_month.Id, added.MonthId);
        _entryRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    private CreateMonthEntryCommand Command(EntryKind kind, Guid memberId) =>
        new(
            new MonthEntryScope(_householdId, _month.Id, kind),
            new CreateMonthEntryRequest { MemberId = memberId, Description = "Rent", Amount = 100m });
}
