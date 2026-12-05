using LifePuzzle.Application.Common;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Application.Services.CreateMonthEntry;
using LifePuzzle.Contracts.Entries;
using LifePuzzle.Domain.Entries;
using LifePuzzle.Domain.Members;
using LifePuzzle.Domain.Months;
using Moq;

namespace LifePuzzle.UnitTests.Application.Services;

public class CreateMonthEntryServiceTests
{
    private const string CallerUserId = "caller-uid";

    private readonly Mock<IMonthRepository> _monthRepository = new();
    private readonly Mock<IMonthEntryRepository> _entryRepository = new();
    private readonly Mock<IMemberRepository> _memberRepository = new();
    private readonly Mock<ICurrentUser> _currentUser = new();
    private readonly CreateMonthEntryService _service;
    private readonly Guid _householdId = Guid.NewGuid();
    private readonly Guid _a = Guid.NewGuid();
    private readonly Month _month;

    public CreateMonthEntryServiceTests()
    {
        _currentUser.SetupGet(u => u.UserId).Returns(CallerUserId);
        // The caller is member _a, the household owner.
        _memberRepository.Setup(r => r.GetMembershipAsync(_householdId, CallerUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HouseholdMembership(_a, MemberRole.Owner));
        _service = new CreateMonthEntryService(
            _monthRepository.Object,
            _entryRepository.Object,
            new EntryWriteAccess(_memberRepository.Object, _currentUser.Object));
        _month = Month.Create(_householdId, 2026, 12, 0m, [_a]);
        _monthRepository.Setup(r => r.GetAsync(_householdId, _month.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_month);
    }

    [Fact]
    public async Task ExecuteAsync_MemberNotParticipant_ReturnsValidationError()
    {
        // The owner may write for an unlinked member, who is not in the month.
        var outsider = Member.Create(_householdId, "Outsider");
        _memberRepository.Setup(r => r.GetAsync(_householdId, outsider.Id, It.IsAny<CancellationToken>())).ReturnsAsync(outsider);

        var result = await _service.ExecuteAsync(Command(EntryKind.Income, outsider.Id), CancellationToken.None);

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

    [Fact]
    public async Task ExecuteAsync_NewMonth_BecomesOpen()
    {
        await _service.ExecuteAsync(Command(EntryKind.Income, _a), CancellationToken.None);

        Assert.Equal(MonthStatus.Open, _month.Status);
    }

    [Fact]
    public async Task ExecuteAsync_OpenMonth_StaysOpen()
    {
        _month.MarkEdited();

        var result = await _service.ExecuteAsync(Command(EntryKind.Income, _a), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(MonthStatus.Open, _month.Status);
    }

    [Fact]
    public async Task ExecuteAsync_SettledMonth_ReturnsConflictAndChangesNothing()
    {
        _month.Settle(DateTimeOffset.UtcNow);

        var result = await _service.ExecuteAsync(Command(EntryKind.Income, _a), CancellationToken.None);

        Assert.Equal("Month.Settled", result.Error!.Code);
        _entryRepository.Verify(r => r.Add(It.IsAny<MonthEntry>()), Times.Never);
        _entryRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_ForAnotherMember_ReturnsForbiddenBeforeSettledAndParticipantChecks()
    {
        _month.Settle(DateTimeOffset.UtcNow);
        var other = Member.CreateLinked(_householdId, "Other", MemberRole.Member, "other-uid", "other@example.com");
        _memberRepository.Setup(r => r.GetAsync(_householdId, other.Id, It.IsAny<CancellationToken>())).ReturnsAsync(other);

        var result = await _service.ExecuteAsync(Command(EntryKind.Income, other.Id), CancellationToken.None);

        Assert.Equal("Entry.NotYourEntry", result.Error!.Code);
        _entryRepository.Verify(r => r.Add(It.IsAny<MonthEntry>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_MonthMissingForAnotherMember_ReturnsNotFoundBeforeForbidden()
    {
        var command = new CreateMonthEntryCommand(
            new MonthEntryScope(_householdId, Guid.NewGuid(), EntryKind.Income),
            new CreateMonthEntryRequest { MemberId = Guid.NewGuid(), Description = "Salary", Amount = 1m });

        var result = await _service.ExecuteAsync(command, CancellationToken.None);

        Assert.Equal("Month.NotFound", result.Error!.Code);
    }

    private CreateMonthEntryCommand Command(EntryKind kind, Guid memberId) =>
        new(
            new MonthEntryScope(_householdId, _month.Id, kind),
            new CreateMonthEntryRequest { MemberId = memberId, Description = "Rent", Amount = 100m });
}
