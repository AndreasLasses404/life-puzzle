using LifePuzzle.Application.Common;
using LifePuzzle.Application.Realtime;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Application.Services.UpdateGroceryItem;
using LifePuzzle.Contracts.GroceryLists;
using LifePuzzle.Domain.GroceryLists;
using Moq;

namespace LifePuzzle.UnitTests.Application.Services;

public class UpdateGroceryItemServiceTests
{
    private readonly Mock<IGroceryListRepository> _listRepository = new();
    private readonly Mock<IGroceryItemRepository> _itemRepository = new();
    private readonly Mock<IPantryItemRepository> _pantryRepository = new();
    private readonly Mock<IGroceryListNotifier> _notifier = new();
    private readonly UpdateGroceryItemService _service;
    private readonly Guid _householdId = Guid.NewGuid();
    private readonly GroceryList _list;
    private readonly GroceryItem _item;

    public UpdateGroceryItemServiceTests()
    {
        _service = new UpdateGroceryItemService(_listRepository.Object, _itemRepository.Object, _pantryRepository.Object, _notifier.Object);
        _list = GroceryList.Create(_householdId, "Weekly");
        _item = GroceryItem.Create(_list.Id, "Milk", null);
        _listRepository.Setup(r => r.GetAsync(_householdId, _list.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_list);
        _itemRepository.Setup(r => r.GetAsync(_list.Id, _item.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_item);
    }

    [Fact]
    public async Task ExecuteAsync_ListDone_ReturnsConflictAndChangesNothing()
    {
        _list.MarkDone(Guid.NewGuid(), DateTimeOffset.UtcNow);

        var result = await _service.ExecuteAsync(Command(_item.Id), CancellationToken.None);

        Assert.Equal("GroceryList.Done", result.Error!.Code);
        Assert.False(_item.IsChecked);
        _itemRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        _notifier.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ExecuteAsync_CheckItem_SavesAndNotifiesHousehold()
    {
        var result = await _service.ExecuteAsync(Command(_item.Id), CancellationToken.None);

        Assert.True(_item.IsChecked);
        Assert.True(result.Value.IsChecked);
        _itemRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        _notifier.Verify(n => n.GroceryItemUpdatedAsync(_householdId, result.Value), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_CategoryGivenThenOmitted_SetsThenClearsIt()
    {
        var withCategory = new UpdateGroceryItemCommand(
            new GroceryItemKey(new GroceryListKey(_householdId, _list.Id), _item.Id),
            new UpdateGroceryItemRequest { Name = "Milk", Category = "Dairy" });

        var first = await _service.ExecuteAsync(withCategory, CancellationToken.None);
        Assert.Equal("Dairy", first.Value.Category);
        Assert.Equal(GroceryCategory.Dairy, _item.Category);

        var second = await _service.ExecuteAsync(Command(_item.Id), CancellationToken.None);
        Assert.Null(second.Value.Category);
        Assert.Null(_item.Category);
    }

    [Fact]
    public async Task ExecuteAsync_ItemMissing_ReturnsNotFoundAndDoesNotNotify()
    {
        var result = await _service.ExecuteAsync(Command(Guid.NewGuid()), CancellationToken.None);

        Assert.Equal("GroceryItem.NotFound", result.Error!.Code);
        _notifier.VerifyNoOtherCalls();
    }

    private UpdateGroceryItemCommand Command(Guid itemId) =>
        new(
            new GroceryItemKey(new GroceryListKey(_householdId, _list.Id), itemId),
            new UpdateGroceryItemRequest { Name = "Milk", IsChecked = true });
}
