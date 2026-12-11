using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Realtime;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Application.Services.SetGroceryListStatus;
using LifePuzzle.Contracts.GroceryLists;
using LifePuzzle.Domain.GroceryLists;
using LifePuzzle.Domain.Members;
using Moq;

namespace LifePuzzle.UnitTests.Application.Services;

public class SetGroceryListStatusServiceTests
{
    private const string UserId = "firebase-user";

    private static readonly DateTimeOffset Now = new(2026, 12, 8, 10, 30, 0, TimeSpan.Zero);

    private readonly Mock<IGroceryListRepository> _listRepository = new();
    private readonly Mock<IGroceryItemRepository> _itemRepository = new();
    private readonly Mock<IMemberRepository> _memberRepository = new();
    private readonly Mock<ICurrentUser> _currentUser = new();
    private readonly Mock<IGroceryListNotifier> _notifier = new();
    private readonly Mock<TimeProvider> _timeProvider = new();
    private readonly SetGroceryListStatusService _service;
    private readonly Guid _householdId = Guid.NewGuid();
    private readonly Guid _callerMemberId = Guid.NewGuid();
    private readonly GroceryList _list;

    public SetGroceryListStatusServiceTests()
    {
        _currentUser.SetupGet(u => u.UserId).Returns(UserId);
        _timeProvider.Setup(t => t.GetUtcNow()).Returns(Now);
        _service = new SetGroceryListStatusService(
            _listRepository.Object,
            _itemRepository.Object,
            _memberRepository.Object,
            _currentUser.Object,
            _notifier.Object,
            _timeProvider.Object);
        _list = GroceryList.Create(_householdId, "Weekly");
        _listRepository.Setup(r => r.GetAsync(_householdId, _list.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_list);
        _memberRepository
            .Setup(r => r.GetMembershipAsync(_householdId, UserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HouseholdMembership(_callerMemberId, MemberRole.Member));
        _itemRepository
            .Setup(r => r.GetCountsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<Guid, GroceryItemCounts>());
    }

    [Fact]
    public async Task ExecuteAsync_DoneOnActiveList_MarksDoneSavesThenNotifies()
    {
        _list.SetShopper(Guid.NewGuid());
        var sequence = new MockSequence();
        _listRepository.InSequence(sequence).Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _notifier.InSequence(sequence).Setup(n => n.GroceryListUpdatedAsync(It.IsAny<GroceryListResponse>())).Returns(Task.CompletedTask);

        var result = await _service.ExecuteAsync(Command("Done"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Done", result.Value.Status);
        Assert.Equal(Now, result.Value.CompletedAtUtc);
        Assert.Equal(_callerMemberId, result.Value.CompletedByMemberId);
        Assert.Null(result.Value.ShopperMemberId);
        _notifier.Verify(n => n.GroceryListUpdatedAsync(result.Value), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_DoneOnDoneList_IsNoOpWithoutSaveOrNotify()
    {
        var original = Guid.NewGuid();
        _list.MarkDone(original, Now.AddDays(-1));

        var result = await _service.ExecuteAsync(Command("Done"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Done", result.Value.Status);
        Assert.Equal(original, result.Value.CompletedByMemberId);
        Assert.Equal(Now.AddDays(-1), result.Value.CompletedAtUtc);
        _listRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        _notifier.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ExecuteAsync_ActiveOnDoneList_ReopensSavesAndNotifies()
    {
        _list.MarkDone(_callerMemberId, Now);

        var result = await _service.ExecuteAsync(Command("Active"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Active", result.Value.Status);
        Assert.Null(result.Value.CompletedAtUtc);
        Assert.Null(result.Value.CompletedByMemberId);
        Assert.Null(result.Value.ShopperMemberId);
        _listRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        _notifier.Verify(n => n.GroceryListUpdatedAsync(result.Value), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_ActiveOnActiveList_IsNoOpWithoutSaveOrNotify()
    {
        var result = await _service.ExecuteAsync(Command("Active"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Active", result.Value.Status);
        _listRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        _notifier.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData("")]
    [InlineData("done")]
    [InlineData("Settled")]
    [InlineData("2")]
    public async Task ExecuteAsync_UnknownStatus_ReturnsValidationError(string status)
    {
        var result = await _service.ExecuteAsync(Command(status), CancellationToken.None);

        Assert.Equal("GroceryList.InvalidStatus", result.Error!.Code);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        _listRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        _notifier.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ExecuteAsync_ListMissing_ReturnsNotFound()
    {
        var result = await _service.ExecuteAsync(
            new SetGroceryListStatusCommand(new GroceryListKey(_householdId, Guid.NewGuid()), new SetGroceryListStatusRequest { Status = "Done" }),
            CancellationToken.None);

        Assert.Equal("GroceryList.NotFound", result.Error!.Code);
        _notifier.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ExecuteAsync_CallerNotInHousehold_ReturnsHouseholdNotFoundAndLeavesListActive()
    {
        _memberRepository
            .Setup(r => r.GetMembershipAsync(_householdId, UserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((HouseholdMembership?)null);

        var result = await _service.ExecuteAsync(Command("Done"), CancellationToken.None);

        Assert.Equal("Household.NotFound", result.Error!.Code);
        Assert.False(_list.IsDone);
        _listRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        _notifier.VerifyNoOtherCalls();
    }

    private SetGroceryListStatusCommand Command(string status) =>
        new(new GroceryListKey(_householdId, _list.Id), new SetGroceryListStatusRequest { Status = status });
}
