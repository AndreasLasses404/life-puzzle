using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Exceptions;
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
    private readonly Mock<IGroceryCategoryRepository> _categoryRepository = new();
    private readonly Mock<IPantryItemRepository> _pantryRepository = new();
    private readonly Mock<IGroceryListNotifier> _notifier = new();
    private readonly UpdateGroceryItemService _service;
    private readonly Guid _householdId = Guid.NewGuid();
    private readonly GroceryList _list;
    private readonly GroceryItem _item;

    public UpdateGroceryItemServiceTests()
    {
        _service = new UpdateGroceryItemService(
            _listRepository.Object,
            _itemRepository.Object,
            _categoryRepository.Object,
            _pantryRepository.Object,
            _notifier.Object);
        _list = GroceryList.Create(_householdId, "Weekly");
        _item = GroceryItem.Create(_list.Id, "Milk", null);
        _listRepository.Setup(r => r.GetAsync(_householdId, _list.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_list);
        _itemRepository.Setup(r => r.GetAsync(_list.Id, _item.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_item);
        SetCategories();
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
        var dairy = GroceryCategory.Create(_list.Id, "Dairy", 0);
        SetCategories(dairy);

        var first = await _service.ExecuteAsync(WithCategory(" dairy "), CancellationToken.None);
        Assert.Equal("Dairy", first.Value.Category);
        Assert.Equal(dairy.Id, _item.CategoryId);

        var second = await _service.ExecuteAsync(Command(_item.Id), CancellationToken.None);
        Assert.Null(second.Value.Category);
        Assert.Null(_item.CategoryId);
        _categoryRepository.Verify(r => r.Add(It.IsAny<GroceryCategory>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_UnknownCategoryName_CreatesItAndNotifiesBeforeTheItem()
    {
        SetCategories(GroceryCategory.Create(_list.Id, "Bakery", 0));
        var sequence = new MockSequence();
        _notifier.InSequence(sequence).Setup(n => n.GroceryCategoryCreatedAsync(_householdId, It.IsAny<GroceryCategoryResponse>())).Returns(Task.CompletedTask);
        _notifier.InSequence(sequence).Setup(n => n.GroceryItemUpdatedAsync(_householdId, It.IsAny<GroceryItemResponse>())).Returns(Task.CompletedTask);

        var result = await _service.ExecuteAsync(WithCategory("Dairy"), CancellationToken.None);

        Assert.Equal("Dairy", result.Value.Category);
        _categoryRepository.Verify(r => r.Add(It.Is<GroceryCategory>(c => c.Name == "Dairy" && c.Position == 1)), Times.Once);
        _notifier.Verify(n => n.GroceryCategoryCreatedAsync(_householdId, It.Is<GroceryCategoryResponse>(c => c.Name == "Dairy")), Times.Once);
        _notifier.Verify(n => n.GroceryItemUpdatedAsync(_householdId, result.Value), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_UnknownCategoryOnFullList_ReturnsConflictAndSavesNothing()
    {
        SetCategories(Enumerable.Range(0, GroceryCategory.MaxPerList).Select(i => GroceryCategory.Create(_list.Id, "C" + i, i)).ToArray());

        var result = await _service.ExecuteAsync(WithCategory("One more"), CancellationToken.None);

        Assert.Equal("GroceryCategory.Full", result.Error!.Code);
        _itemRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        Assert.Null(_item.CategoryId);
        _notifier.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ExecuteAsync_LostRaceOnSave_ReturnsConflictAndDoesNotNotify()
    {
        _itemRepository.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new PersistenceConflictException("conflict", new InvalidOperationException()));

        var result = await _service.ExecuteAsync(WithCategory("Dairy"), CancellationToken.None);

        Assert.Equal("GroceryCategory.Conflict", result.Error!.Code);
        _notifier.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ExecuteAsync_CategoryChanged_MovesToTheEndOfTheNewCategory()
    {
        var dairy = GroceryCategory.Create(_list.Id, "Dairy", 0);
        SetCategories(dairy);
        _itemRepository.Setup(r => r.GetNextPositionAsync(_list.Id, dairy.Id, It.IsAny<CancellationToken>())).ReturnsAsync(4);

        var result = await _service.ExecuteAsync(WithCategory("Dairy"), CancellationToken.None);

        Assert.Equal(4, result.Value.Position);
        Assert.Equal(dairy.Id, _item.CategoryId);
        Assert.Equal(4, _item.Position);
    }

    [Fact]
    public async Task ExecuteAsync_CategoryUnchanged_KeepsThePosition()
    {
        var dairy = GroceryCategory.Create(_list.Id, "Dairy", 0);
        SetCategories(dairy);
        _item.MoveTo(dairy, 2);
        _itemRepository.Setup(r => r.GetNextPositionAsync(It.IsAny<Guid>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>())).ReturnsAsync(9);

        // A different spelling of the same category is not a category change.
        var result = await _service.ExecuteAsync(WithCategory("dairy"), CancellationToken.None);

        Assert.Equal(2, result.Value.Position);
        _itemRepository.Verify(r => r.GetNextPositionAsync(It.IsAny<Guid>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_ItemMissing_ReturnsNotFoundAndDoesNotNotify()
    {
        var result = await _service.ExecuteAsync(Command(Guid.NewGuid()), CancellationToken.None);

        Assert.Equal("GroceryItem.NotFound", result.Error!.Code);
        _notifier.VerifyNoOtherCalls();
    }

    private void SetCategories(params GroceryCategory[] categories) =>
        _categoryRepository.Setup(r => r.GetByListAsync(_list.Id, It.IsAny<CancellationToken>())).ReturnsAsync(categories);

    private UpdateGroceryItemCommand WithCategory(string? category) =>
        new(
            new GroceryItemKey(new GroceryListKey(_householdId, _list.Id), _item.Id),
            new UpdateGroceryItemRequest { Name = "Milk", Category = category });

    private UpdateGroceryItemCommand Command(Guid itemId) =>
        new(
            new GroceryItemKey(new GroceryListKey(_householdId, _list.Id), itemId),
            new UpdateGroceryItemRequest { Name = "Milk", IsChecked = true });
}
