using LifePuzzle.Application.Common.Exceptions;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Application.Services.CreateNextMonth;
using LifePuzzle.Domain.Entries;
using LifePuzzle.Domain.Months;
using Moq;

namespace LifePuzzle.UnitTests.Application.Services;

public class CreateNextMonthServiceTests
{
    private readonly Mock<IHouseholdRepository> _householdRepository = new();
    private readonly Mock<IMemberRepository> _memberRepository = new();
    private readonly Mock<IMonthRepository> _monthRepository = new();
    private readonly Mock<IMonthEntryRepository> _entryRepository = new();
    private readonly CreateNextMonthService _service;
    private readonly Guid _householdId = Guid.NewGuid();
    private readonly Guid _a = Guid.NewGuid();
    private readonly Guid _b = Guid.NewGuid();

    public CreateNextMonthServiceTests()
    {
        _service = new CreateNextMonthService(
            _householdRepository.Object,
            _memberRepository.Object,
            _monthRepository.Object,
            _entryRepository.Object);
        _householdRepository.Setup(r => r.ExistsAsync(_householdId, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _memberRepository.Setup(r => r.GetIdsAsync(_householdId, It.IsAny<CancellationToken>())).ReturnsAsync([_a, _b]);
        _entryRepository.Setup(r => r.GetByMonthAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
    }

    [Fact]
    public async Task ExecuteAsync_CopiesBudgetParticipantsAndEntriesIntoTheFollowingMonth()
    {
        var source = LatestMonth(2026, 11, foodBudget: 8000m);
        var salary = MonthEntry.Create(source.Id, EntryKind.Income, _a, "Salary", 30000m);
        var rent = MonthEntry.Create(source.Id, EntryKind.Expense, _b, "Rent", 9000m);
        _entryRepository.Setup(r => r.GetByMonthAsync(source.Id, It.IsAny<CancellationToken>())).ReturnsAsync([salary, rent]);
        Month? addedMonth = null;
        var addedEntries = new List<MonthEntry>();
        _monthRepository.Setup(r => r.Add(It.IsAny<Month>())).Callback<Month>(m => addedMonth = m);
        _entryRepository.Setup(r => r.Add(It.IsAny<MonthEntry>())).Callback<MonthEntry>(addedEntries.Add);

        var result = await _service.ExecuteAsync(new CreateNextMonthCommand(_householdId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal((2026, 12), (result.Value.Year, result.Value.Month));
        Assert.Equal("New", result.Value.Status);
        Assert.Equal(source.Id, result.Value.CopiedFromMonthId);
        Assert.Equal(8000m, result.Value.FoodBudget);
        Assert.Equal([_a, _b], result.Value.ParticipantIds);
        Assert.Equal(addedMonth!.Id, result.Value.Id);
        Assert.Equal(2, addedEntries.Count);
        Assert.All(addedEntries, e => Assert.Equal(addedMonth.Id, e.MonthId));
        Assert.Contains(addedEntries, e => (e.Kind, e.MemberId, e.Description, e.Amount) == (EntryKind.Income, _a, "Salary", 30000m));
        Assert.Contains(addedEntries, e => (e.Kind, e.MemberId, e.Description, e.Amount) == (EntryKind.Expense, _b, "Rent", 9000m));
        Assert.DoesNotContain(addedEntries, e => e.Id == salary.Id || e.Id == rent.Id);
        _monthRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_CopiesSourceParticipantsEvenWhenOneIsAChild()
    {
        // _b is a child: only _a is an adult, yet the copy keeps both participants of the source month.
        _memberRepository.Setup(r => r.GetAdultIdsAsync(_householdId, It.IsAny<CancellationToken>())).ReturnsAsync([_a]);
        LatestMonth(2026, 11);

        var result = await _service.ExecuteAsync(new CreateNextMonthCommand(_householdId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal([_a, _b], result.Value.ParticipantIds);
        _memberRepository.Verify(r => r.GetAdultIdsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_DecemberRollsOverToJanuaryOfNextYear()
    {
        LatestMonth(2026, 12);

        var result = await _service.ExecuteAsync(new CreateNextMonthCommand(_householdId), CancellationToken.None);

        Assert.Equal((2027, 1), (result.Value.Year, result.Value.Month));
    }

    [Theory]
    [InlineData(MonthStatus.New)]
    [InlineData(MonthStatus.Open)]
    [InlineData(MonthStatus.Settled)]
    public async Task ExecuteAsync_CopiesFromTheLatestMonthWhateverItsStatus(MonthStatus status)
    {
        var source = LatestMonth(2026, 5);
        if (status != MonthStatus.New)
        {
            source.MarkEdited();
        }

        if (status == MonthStatus.Settled)
        {
            source.Settle(DateTimeOffset.UtcNow);
        }

        var result = await _service.ExecuteAsync(new CreateNextMonthCommand(_householdId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("New", result.Value.Status);
        Assert.Null(result.Value.SettledAtUtc);
        Assert.Equal(source.Id, result.Value.CopiedFromMonthId);
    }

    [Fact]
    public async Task ExecuteAsync_NoMonths_ReturnsConflict()
    {
        var result = await _service.ExecuteAsync(new CreateNextMonthCommand(_householdId), CancellationToken.None);

        Assert.Equal("Month.NoPreviousMonth", result.Error!.Code);
        _monthRepository.Verify(r => r.Add(It.IsAny<Month>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_LatestMonthIsDecember2100_ReturnsValidationError()
    {
        LatestMonth(2100, 12);

        var result = await _service.ExecuteAsync(new CreateNextMonthCommand(_householdId), CancellationToken.None);

        Assert.Equal("Month.NextMonthOutOfRange", result.Error!.Code);
        _monthRepository.Verify(r => r.Add(It.IsAny<Month>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_LatestMonthIsNovember2100_ReturnsDecember2100()
    {
        LatestMonth(2100, 11);

        var result = await _service.ExecuteAsync(new CreateNextMonthCommand(_householdId), CancellationToken.None);

        Assert.Equal((2100, 12), (result.Value.Year, result.Value.Month));
    }

    [Fact]
    public async Task ExecuteAsync_ConcurrentDuplicate_ReturnsConflict()
    {
        LatestMonth(2026, 11);
        _monthRepository.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new PersistenceConflictException("race", new Exception()));

        var result = await _service.ExecuteAsync(new CreateNextMonthCommand(_householdId), CancellationToken.None);

        Assert.Equal("Month.AlreadyExists", result.Error!.Code);
    }

    [Fact]
    public async Task ExecuteAsync_SourceParticipantNoLongerMember_ReturnsInvalidParticipants()
    {
        LatestMonth(2026, 11);
        _memberRepository.Setup(r => r.GetIdsAsync(_householdId, It.IsAny<CancellationToken>())).ReturnsAsync([_a]);

        var result = await _service.ExecuteAsync(new CreateNextMonthCommand(_householdId), CancellationToken.None);

        Assert.Equal("Month.InvalidParticipants", result.Error!.Code);
    }

    [Fact]
    public async Task ExecuteAsync_HouseholdMissing_ReturnsNotFound()
    {
        _householdRepository.Setup(r => r.ExistsAsync(_householdId, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var result = await _service.ExecuteAsync(new CreateNextMonthCommand(_householdId), CancellationToken.None);

        Assert.Equal("Household.NotFound", result.Error!.Code);
    }

    private Month LatestMonth(int year, int monthNumber, decimal foodBudget = 0m)
    {
        var month = Month.Create(_householdId, year, monthNumber, foodBudget, [_a, _b]);
        _monthRepository.Setup(r => r.GetLatestAsync(_householdId, It.IsAny<CancellationToken>())).ReturnsAsync(month);
        return month;
    }
}
