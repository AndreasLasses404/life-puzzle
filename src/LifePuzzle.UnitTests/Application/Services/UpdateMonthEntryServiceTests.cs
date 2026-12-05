using LifePuzzle.Application.Common;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Application.Services.UpdateMonthEntry;
using LifePuzzle.Contracts.Entries;
using LifePuzzle.Domain.Entries;
using LifePuzzle.Domain.Members;
using LifePuzzle.Domain.Months;
using Moq;

namespace LifePuzzle.UnitTests.Application.Services;

public class UpdateMonthEntryServiceTests
{
    private const string CallerUserId = "caller-uid";

    private readonly Mock<IMonthRepository> _monthRepository = new();
    private readonly Mock<IMonthEntryRepository> _entryRepository = new();
    private readonly Mock<IMemberRepository> _memberRepository = new();
    private readonly Mock<ICurrentUser> _currentUser = new();
    private readonly UpdateMonthEntryService _service;
    private readonly Guid _householdId = Guid.NewGuid();
    private readonly Guid _a = Guid.NewGuid();
    private readonly Month _month;
    private readonly MonthEntry _entry;

    public UpdateMonthEntryServiceTests()
    {
        _currentUser.SetupGet(u => u.UserId).Returns(CallerUserId);
        // The caller is member _a, the household owner.
        _memberRepository.Setup(r => r.GetMembershipAsync(_householdId, CallerUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HouseholdMembership(_a, MemberRole.Owner));
        _service = new UpdateMonthEntryService(
            _monthRepository.Object,
            _entryRepository.Object,
            new EntryWriteAccess(_memberRepository.Object, _currentUser.Object));
        _month = Month.Create(_householdId, 2026, 12, 0m, [_a]);
        _entry = MonthEntry.Create(_month.Id, EntryKind.Income, _a, "Salary", 1000m);
        _monthRepository.Setup(r => r.GetAsync(_householdId, _month.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_month);
        _entryRepository.Setup(r => r.GetAsync(_month.Id, EntryKind.Income, _entry.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_entry);
    }

    [Fact]
    public async Task ExecuteAsync_MoveToNonParticipant_ReturnsValidationError()
    {
        // The owner may write for an unlinked member, who is not in the month.
        var outsider = Member.Create(_householdId, "Outsider");
        _memberRepository.Setup(r => r.GetAsync(_householdId, outsider.Id, It.IsAny<CancellationToken>())).ReturnsAsync(outsider);

        var result = await _service.ExecuteAsync(Command(_entry.Id, outsider.Id), CancellationToken.None);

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

    [Fact]
    public async Task ExecuteAsync_NewMonth_BecomesOpen()
    {
        await _service.ExecuteAsync(Command(_entry.Id, _a), CancellationToken.None);

        Assert.Equal(MonthStatus.Open, _month.Status);
    }

    [Fact]
    public async Task ExecuteAsync_SettledMonth_ReturnsConflictAndChangesNothing()
    {
        _month.Settle(DateTimeOffset.UtcNow);

        var result = await _service.ExecuteAsync(Command(_entry.Id, _a), CancellationToken.None);

        Assert.Equal("Month.Settled", result.Error!.Code);
        Assert.Equal(1000m, _entry.Amount);
        _entryRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_EntryOfAnotherLinkedMember_ReturnsForbidden()
    {
        var other = Member.CreateLinked(_householdId, "Other", MemberRole.Member, "other-uid", "other@example.com");
        _memberRepository.Setup(r => r.GetAsync(_householdId, other.Id, It.IsAny<CancellationToken>())).ReturnsAsync(other);
        var theirs = MonthEntry.Create(_month.Id, EntryKind.Income, other.Id, "Salary", 500m);
        _entryRepository.Setup(r => r.GetAsync(_month.Id, EntryKind.Income, theirs.Id, It.IsAny<CancellationToken>())).ReturnsAsync(theirs);

        var result = await _service.ExecuteAsync(Command(theirs.Id, _a), CancellationToken.None);

        Assert.Equal("Entry.NotYourEntry", result.Error!.Code);
        Assert.Equal(other.Id, theirs.MemberId);
        _entryRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_MoveOwnEntryToAnotherLinkedMember_ReturnsForbidden()
    {
        var other = Member.CreateLinked(_householdId, "Other", MemberRole.Member, "other-uid", "other@example.com");
        _memberRepository.Setup(r => r.GetAsync(_householdId, other.Id, It.IsAny<CancellationToken>())).ReturnsAsync(other);

        var result = await _service.ExecuteAsync(Command(_entry.Id, other.Id), CancellationToken.None);

        Assert.Equal("Entry.NotYourEntry", result.Error!.Code);
        Assert.Equal(_a, _entry.MemberId);
        _entryRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_ForbiddenComesBeforeSettled()
    {
        _month.Settle(DateTimeOffset.UtcNow);
        var other = Member.CreateLinked(_householdId, "Other", MemberRole.Member, "other-uid", "other@example.com");
        _memberRepository.Setup(r => r.GetAsync(_householdId, other.Id, It.IsAny<CancellationToken>())).ReturnsAsync(other);

        var result = await _service.ExecuteAsync(Command(_entry.Id, other.Id), CancellationToken.None);

        Assert.Equal("Entry.NotYourEntry", result.Error!.Code);
    }

    private UpdateMonthEntryCommand Command(Guid entryId, Guid memberId) =>
        new(
            new MonthEntryKey(new MonthEntryScope(_householdId, _month.Id, EntryKind.Income), entryId),
            new UpdateMonthEntryRequest { MemberId = memberId, Description = "Salary", Amount = 2000m });
}
