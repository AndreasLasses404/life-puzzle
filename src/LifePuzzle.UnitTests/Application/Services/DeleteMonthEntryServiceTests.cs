using LifePuzzle.Application.Common;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Application.Services.DeleteMonthEntry;
using LifePuzzle.Domain.Entries;
using LifePuzzle.Domain.Members;
using LifePuzzle.Domain.Months;
using Moq;

namespace LifePuzzle.UnitTests.Application.Services;

public class DeleteMonthEntryServiceTests
{
    private const string CallerUserId = "caller-uid";

    private readonly Mock<IMonthRepository> _monthRepository = new();
    private readonly Mock<IMonthEntryRepository> _entryRepository = new();
    private readonly Mock<IMemberRepository> _memberRepository = new();
    private readonly Mock<ICurrentUser> _currentUser = new();
    private readonly DeleteMonthEntryService _service;
    private readonly Guid _householdId = Guid.NewGuid();
    private readonly Guid _me = Guid.NewGuid();
    private readonly Month _month;
    private readonly MonthEntry _entry;

    public DeleteMonthEntryServiceTests()
    {
        _currentUser.SetupGet(u => u.UserId).Returns(CallerUserId);
        // The caller is the plain member _me.
        _memberRepository.Setup(r => r.GetMembershipAsync(_householdId, CallerUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HouseholdMembership(_me, MemberRole.Member));
        _service = new DeleteMonthEntryService(
            _monthRepository.Object,
            _entryRepository.Object,
            new EntryWriteAccess(_memberRepository.Object, _currentUser.Object));
        _month = Month.Create(_householdId, 2026, 12, 0m, [_me]);
        _entry = MonthEntry.Create(_month.Id, EntryKind.Expense, _me, "Rent", 50m);
        _monthRepository.Setup(r => r.GetAsync(_householdId, _month.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_month);
        _entryRepository.Setup(r => r.GetAsync(_month.Id, EntryKind.Expense, _entry.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_entry);
    }

    [Fact]
    public async Task ExecuteAsync_OwnEntry_RemovesAndSaves()
    {
        var result = await _service.ExecuteAsync(Key(_entry.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        _entryRepository.Verify(r => r.Remove(_entry), Times.Once);
        _entryRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_NewMonth_BecomesOpen()
    {
        await _service.ExecuteAsync(Key(_entry.Id), CancellationToken.None);

        Assert.Equal(MonthStatus.Open, _month.Status);
    }

    [Fact]
    public async Task ExecuteAsync_MonthMissing_ReturnsNotFound()
    {
        var key = new MonthEntryKey(new MonthEntryScope(_householdId, Guid.NewGuid(), EntryKind.Expense), _entry.Id);

        var result = await _service.ExecuteAsync(key, CancellationToken.None);

        Assert.Equal("Month.NotFound", result.Error!.Code);
    }

    [Fact]
    public async Task ExecuteAsync_EntryMissing_ReturnsExpenseNotFound()
    {
        var result = await _service.ExecuteAsync(Key(Guid.NewGuid()), CancellationToken.None);

        Assert.Equal("Expense.NotFound", result.Error!.Code);
    }

    [Fact]
    public async Task ExecuteAsync_EntryOfUnlinkedMemberAsPlainMember_ReturnsForbidden()
    {
        var child = Member.Create(_householdId, "Child");
        _memberRepository.Setup(r => r.GetAsync(_householdId, child.Id, It.IsAny<CancellationToken>())).ReturnsAsync(child);
        var theirs = MonthEntry.Create(_month.Id, EntryKind.Expense, child.Id, "Toys", 20m);
        _entryRepository.Setup(r => r.GetAsync(_month.Id, EntryKind.Expense, theirs.Id, It.IsAny<CancellationToken>())).ReturnsAsync(theirs);

        var result = await _service.ExecuteAsync(Key(theirs.Id), CancellationToken.None);

        Assert.Equal("Entry.NotYourEntry", result.Error!.Code);
        _entryRepository.Verify(r => r.Remove(It.IsAny<MonthEntry>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_SettledMonth_ReturnsConflictAndChangesNothing()
    {
        _month.Settle(DateTimeOffset.UtcNow);

        var result = await _service.ExecuteAsync(Key(_entry.Id), CancellationToken.None);

        Assert.Equal("Month.Settled", result.Error!.Code);
        _entryRepository.Verify(r => r.Remove(It.IsAny<MonthEntry>()), Times.Never);
        _entryRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    private MonthEntryKey Key(Guid entryId) =>
        new(new MonthEntryScope(_householdId, _month.Id, EntryKind.Expense), entryId);
}
