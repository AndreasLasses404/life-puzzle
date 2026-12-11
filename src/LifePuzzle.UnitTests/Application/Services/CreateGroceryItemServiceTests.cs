using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Exceptions;
using LifePuzzle.Application.Realtime;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Application.Services.CreateGroceryItem;
using LifePuzzle.Contracts.GroceryLists;
using LifePuzzle.Domain.GroceryLists;
using Moq;

namespace LifePuzzle.UnitTests.Application.Services;

public class CreateGroceryItemServiceTests
{
    private readonly Mock<IGroceryListRepository> _listRepository = new();
    private readonly Mock<IGroceryItemRepository> _itemRepository = new();
    private readonly Mock<IGroceryCategoryRepository> _categoryRepository = new();
    private readonly Mock<IPantryItemRepository> _pantryRepository = new();
    private readonly Mock<IGroceryListNotifier> _notifier = new();
    private readonly CreateGroceryItemService _service;
    private readonly Guid _householdId = Guid.NewGuid();
    private readonly GroceryList _list;

    public CreateGroceryItemServiceTests()
    {
        _service = new CreateGroceryItemService(
            _listRepository.Object,
            _itemRepository.Object,
            _categoryRepository.Object,
            _pantryRepository.Object,
            _notifier.Object);
        _list = GroceryList.Create(_householdId, "Weekly");
        _listRepository.Setup(r => r.GetAsync(_householdId, _list.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_list);
        SetCategories();
    }

    [Fact]
    public async Task ExecuteAsync_ListDone_ReturnsConflictAndChangesNothing()
    {
        _list.MarkDone(Guid.NewGuid(), DateTimeOffset.UtcNow);

        var result = await _service.ExecuteAsync(Command(_list.Id), CancellationToken.None);

        Assert.Equal("GroceryList.Done", result.Error!.Code);
        _itemRepository.Verify(r => r.Add(It.IsAny<GroceryItem>()), Times.Never);
        _itemRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        _notifier.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ExecuteAsync_Valid_SavesThenNotifiesHousehold()
    {
        var sequence = new MockSequence();
        _itemRepository.InSequence(sequence).Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _notifier.InSequence(sequence)
            .Setup(n => n.GroceryItemCreatedAsync(_householdId, It.IsAny<GroceryItemResponse>()))
            .Returns(Task.CompletedTask);

        var result = await _service.ExecuteAsync(Command(_list.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Milk", result.Value.Name);
        Assert.False(result.Value.IsChecked);
        _itemRepository.Verify(r => r.Add(It.Is<GroceryItem>(i => i.GroceryListId == _list.Id)), Times.Once);
        _notifier.Verify(n => n.GroceryItemCreatedAsync(_householdId, result.Value), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_UnknownCategoryName_CreatesItAtTheEndAndNotifiesBeforeTheItem()
    {
        SetCategories(GroceryCategory.Create(_list.Id, "Bakery", 0));
        var sequence = new MockSequence();
        _notifier.InSequence(sequence).Setup(n => n.GroceryCategoryCreatedAsync(_householdId, It.IsAny<GroceryCategoryResponse>())).Returns(Task.CompletedTask);
        _notifier.InSequence(sequence).Setup(n => n.GroceryItemCreatedAsync(_householdId, It.IsAny<GroceryItemResponse>())).Returns(Task.CompletedTask);

        var result = await _service.ExecuteAsync(WithCategory("  Dairy "), CancellationToken.None);

        Assert.Equal("Dairy", result.Value.Category);
        _categoryRepository.Verify(r => r.Add(It.Is<GroceryCategory>(c => c.Name == "Dairy" && c.Position == 1 && c.GroceryListId == _list.Id)), Times.Once);
        _itemRepository.Verify(r => r.Add(It.Is<GroceryItem>(i => i.Category!.Name == "Dairy" && i.CategoryId == i.Category.Id)), Times.Once);
        _notifier.Verify(n => n.GroceryCategoryCreatedAsync(_householdId, It.Is<GroceryCategoryResponse>(c => c.Name == "Dairy" && c.Position == 1)), Times.Once);
        _notifier.Verify(n => n.GroceryItemCreatedAsync(_householdId, result.Value), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_GroupHasItems_AppendsAtTheNextPositionOfTheTargetGroup()
    {
        var dairy = GroceryCategory.Create(_list.Id, "Dairy", 0);
        SetCategories(dairy);
        _itemRepository.Setup(r => r.GetNextPositionAsync(_list.Id, dairy.Id, It.IsAny<CancellationToken>())).ReturnsAsync(3);

        var result = await _service.ExecuteAsync(WithCategory("Dairy"), CancellationToken.None);

        Assert.Equal(3, result.Value.Position);
        _itemRepository.Verify(r => r.Add(It.Is<GroceryItem>(i => i.Position == 3)), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_UncategorisedItem_UsesTheNullCategoryGroup()
    {
        _itemRepository.Setup(r => r.GetNextPositionAsync(_list.Id, null, It.IsAny<CancellationToken>())).ReturnsAsync(5);

        var result = await _service.ExecuteAsync(Command(_list.Id), CancellationToken.None);

        Assert.Equal(5, result.Value.Position);
    }

    [Fact]
    public async Task ExecuteAsync_ExistingCategoryDifferentCase_LinksToItWithStoredSpelling()
    {
        var dairy = GroceryCategory.Create(_list.Id, "Dairy", 0);
        SetCategories(dairy);

        var result = await _service.ExecuteAsync(WithCategory("dAIRY"), CancellationToken.None);

        Assert.Equal("Dairy", result.Value.Category);
        _categoryRepository.Verify(r => r.Add(It.IsAny<GroceryCategory>()), Times.Never);
        _itemRepository.Verify(r => r.Add(It.Is<GroceryItem>(i => i.CategoryId == dairy.Id)), Times.Once);
        _notifier.Verify(n => n.GroceryCategoryCreatedAsync(It.IsAny<Guid>(), It.IsAny<GroceryCategoryResponse>()), Times.Never);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ExecuteAsync_BlankCategory_IsUncategorized(string? category)
    {
        var result = await _service.ExecuteAsync(WithCategory(category), CancellationToken.None);

        Assert.Null(result.Value.Category);
        _categoryRepository.Verify(r => r.Add(It.IsAny<GroceryCategory>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_CategoryNameTooLong_ReturnsValidationError()
    {
        var result = await _service.ExecuteAsync(WithCategory(new string('x', GroceryCategory.MaxNameLength + 1)), CancellationToken.None);

        Assert.Equal("GroceryCategory.InvalidName", result.Error!.Code);
        _itemRepository.Verify(r => r.Add(It.IsAny<GroceryItem>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_UnknownCategoryOnFullList_ReturnsConflictAndCreatesNothing()
    {
        SetCategories(FullListOfCategories());

        var result = await _service.ExecuteAsync(WithCategory("One more"), CancellationToken.None);

        Assert.Equal("GroceryCategory.Full", result.Error!.Code);
        _categoryRepository.Verify(r => r.Add(It.IsAny<GroceryCategory>()), Times.Never);
        _itemRepository.Verify(r => r.Add(It.IsAny<GroceryItem>()), Times.Never);
        _itemRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        _notifier.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ExecuteAsync_FullListButExistingCategory_StillLinks()
    {
        SetCategories(FullListOfCategories());

        var result = await _service.ExecuteAsync(WithCategory("c7"), CancellationToken.None);

        Assert.Equal("C7", result.Value.Category);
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
    public async Task ExecuteAsync_ListMissing_ReturnsNotFoundAndDoesNotNotify()
    {
        var result = await _service.ExecuteAsync(Command(Guid.NewGuid()), CancellationToken.None);

        Assert.Equal("GroceryList.NotFound", result.Error!.Code);
        _itemRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        _notifier.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ExecuteAsync_ListFull_ReturnsConflict()
    {
        _itemRepository.Setup(r => r.CountAsync(_list.Id, It.IsAny<CancellationToken>())).ReturnsAsync(GroceryList.MaxItems);

        var result = await _service.ExecuteAsync(Command(_list.Id), CancellationToken.None);

        Assert.Equal("GroceryList.Full", result.Error!.Code);
        _itemRepository.Verify(r => r.Add(It.IsAny<GroceryItem>()), Times.Never);
        _notifier.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ExecuteAsync_LinkedWithoutQuantity_LinksWithDefaultQuantity()
    {
        var pantryItemId = Guid.NewGuid();
        _pantryRepository.Setup(r => r.ExistsAsync(_householdId, pantryItemId, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var result = await _service.ExecuteAsync(
            new CreateGroceryItemCommand(new GroceryListKey(_householdId, _list.Id), new CreateGroceryItemRequest { Name = "Milk", PantryItemId = pantryItemId }),
            CancellationToken.None);

        Assert.Equal((pantryItemId, 1m), (result.Value.PantryItemId, result.Value.PantryQuantity));
    }

    [Fact]
    public async Task ExecuteAsync_LinkedToOtherHouseholdsPantryItem_ReturnsValidationError()
    {
        var result = await _service.ExecuteAsync(
            new CreateGroceryItemCommand(new GroceryListKey(_householdId, _list.Id), new CreateGroceryItemRequest { Name = "Milk", PantryItemId = Guid.NewGuid() }),
            CancellationToken.None);

        Assert.Equal("GroceryItem.PantryItemNotFound", result.Error!.Code);
        _itemRepository.Verify(r => r.Add(It.IsAny<GroceryItem>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_PantryQuantityWithoutPantryItem_ReturnsValidationError()
    {
        var result = await _service.ExecuteAsync(
            new CreateGroceryItemCommand(new GroceryListKey(_householdId, _list.Id), new CreateGroceryItemRequest { Name = "Milk", PantryQuantity = 2m }),
            CancellationToken.None);

        Assert.Equal("GroceryItem.PantryQuantityWithoutPantryItem", result.Error!.Code);
    }

    private void SetCategories(params GroceryCategory[] categories) =>
        _categoryRepository.Setup(r => r.GetByListAsync(_list.Id, It.IsAny<CancellationToken>())).ReturnsAsync(categories);

    private GroceryCategory[] FullListOfCategories() =>
        Enumerable.Range(0, GroceryCategory.MaxPerList).Select(i => GroceryCategory.Create(_list.Id, "C" + i, i)).ToArray();

    private CreateGroceryItemCommand WithCategory(string? category) =>
        new(new GroceryListKey(_householdId, _list.Id), new CreateGroceryItemRequest { Name = "Milk", Category = category });

    private CreateGroceryItemCommand Command(Guid listId) =>
        new(new GroceryListKey(_householdId, listId), new CreateGroceryItemRequest { Name = "Milk", Quantity = "2 l" });
}
