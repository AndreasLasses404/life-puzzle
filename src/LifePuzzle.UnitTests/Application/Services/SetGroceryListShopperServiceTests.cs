using LifePuzzle.Application.Common;
using LifePuzzle.Application.Realtime;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Application.Services.SetGroceryListShopper;
using LifePuzzle.Contracts.GroceryLists;
using LifePuzzle.Domain.GroceryLists;
using Moq;

namespace LifePuzzle.UnitTests.Application.Services;

public class SetGroceryListShopperServiceTests
{
    private readonly Mock<IGroceryListRepository> _listRepository = new();
    private readonly Mock<IMemberRepository> _memberRepository = new();
    private readonly Mock<IGroceryItemRepository> _itemRepository = new();
    private readonly Mock<IGroceryListNotifier> _notifier = new();
    private readonly SetGroceryListShopperService _service;
    private readonly Guid _householdId = Guid.NewGuid();
    private readonly Guid _memberId = Guid.NewGuid();
    private readonly GroceryList _list;

    public SetGroceryListShopperServiceTests()
    {
        _service = new SetGroceryListShopperService(_listRepository.Object, _memberRepository.Object, _itemRepository.Object, _notifier.Object);
        _list = GroceryList.Create(_householdId, "Weekly");
        _listRepository.Setup(r => r.GetAsync(_householdId, _list.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_list);
        _memberRepository.Setup(r => r.GetIdsAsync(_householdId, It.IsAny<CancellationToken>())).ReturnsAsync([_memberId]);
        _itemRepository
            .Setup(r => r.GetCountsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<Guid, GroceryItemCounts> { [_list.Id] = new(3, 1) });
    }

    [Fact]
    public async Task ExecuteAsync_HouseholdMember_SavesThenNotifiesListUpdated()
    {
        var sequence = new MockSequence();
        _listRepository.InSequence(sequence).Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _notifier.InSequence(sequence).Setup(n => n.GroceryListUpdatedAsync(It.IsAny<GroceryListResponse>())).Returns(Task.CompletedTask);

        var result = await _service.ExecuteAsync(Command(_list.Id, _memberId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(_memberId, result.Value.ShopperMemberId);
        Assert.Equal(_memberId, _list.ShopperMemberId);
        Assert.Equal((3, 1), (result.Value.ItemCount, result.Value.CheckedItemCount));
        _notifier.Verify(n => n.GroceryListUpdatedAsync(result.Value), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_ListDone_ReturnsConflictAndChangesNothing()
    {
        _list.MarkDone(Guid.NewGuid(), DateTimeOffset.UtcNow);

        var result = await _service.ExecuteAsync(Command(_list.Id, _memberId), CancellationToken.None);

        Assert.Equal("GroceryList.Done", result.Error!.Code);
        Assert.Null(_list.ShopperMemberId);
        _listRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        _notifier.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ExecuteAsync_NullMember_ClearsShopperAndNotifies()
    {
        _list.SetShopper(_memberId);

        var result = await _service.ExecuteAsync(Command(_list.Id, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value.ShopperMemberId);
        Assert.Null(_list.ShopperMemberId);
        _listRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        _notifier.Verify(n => n.GroceryListUpdatedAsync(result.Value), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_NotAHouseholdMember_ReturnsValidationErrorAndDoesNotSaveOrNotify()
    {
        var result = await _service.ExecuteAsync(Command(_list.Id, Guid.NewGuid()), CancellationToken.None);

        Assert.Equal("GroceryList.InvalidShopper", result.Error!.Code);
        Assert.Null(_list.ShopperMemberId);
        _listRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        _notifier.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ExecuteAsync_ListMissing_ReturnsNotFoundBeforeCheckingMember()
    {
        var result = await _service.ExecuteAsync(Command(Guid.NewGuid(), Guid.NewGuid()), CancellationToken.None);

        Assert.Equal("GroceryList.NotFound", result.Error!.Code);
        _memberRepository.Verify(r => r.GetIdsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        _notifier.VerifyNoOtherCalls();
    }

    private SetGroceryListShopperCommand Command(Guid listId, Guid? memberId) =>
        new(new GroceryListKey(_householdId, listId), new SetGroceryListShopperRequest { MemberId = memberId });
}
