using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Exceptions;
using LifePuzzle.Application.Realtime;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Application.Services.MoveGroceryItem;
using LifePuzzle.Contracts.GroceryLists;
using LifePuzzle.Domain.GroceryLists;
using Moq;

namespace LifePuzzle.UnitTests.Application.Services;

public class MoveGroceryItemServiceTests
{
    private readonly Mock<IGroceryListRepository> _listRepository = new();
    private readonly Mock<IGroceryCategoryRepository> _categoryRepository = new();
    private readonly Mock<IGroceryItemRepository> _itemRepository = new();
    private readonly Mock<IGroceryListNotifier> _notifier = new();
    private readonly MoveGroceryItemService _service;
    private readonly Guid _householdId = Guid.NewGuid();
    private readonly GroceryList _list;
    private readonly Dictionary<string, GroceryCategory> _categories;
    private readonly GroceryItem[] _dairy;
    private readonly GroceryItem[] _frozen;

    public MoveGroceryItemServiceTests()
    {
        _service = new MoveGroceryItemService(_listRepository.Object, _categoryRepository.Object, _itemRepository.Object, _notifier.Object);
        _list = GroceryList.Create(_householdId, "Weekly");
        _categories = new[] { "Dairy", "Frozen", "Bakery" }
            .Select((n, i) => GroceryCategory.Create(_list.Id, n, i))
            .ToDictionary(c => c.Name);
        _dairy = new[] { "Milk", "Cheese", "Butter" }.Select((n, i) => GroceryItem.Create(_list.Id, n, null, _categories["Dairy"], position: i)).ToArray();
        _frozen = new[] { "Peas", "Ice cream" }.Select((n, i) => GroceryItem.Create(_list.Id, n, null, _categories["Frozen"], position: i)).ToArray();
        foreach (var category in _categories.Values)
        {
            _categoryRepository.Setup(r => r.GetAsync(_list.Id, category.Id, It.IsAny<CancellationToken>())).ReturnsAsync(category);
        }

        _listRepository.Setup(r => r.GetAsync(_householdId, _list.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_list);
        foreach (var item in _dairy.Concat(_frozen))
        {
            _itemRepository.Setup(r => r.GetAsync(_list.Id, item.Id, It.IsAny<CancellationToken>())).ReturnsAsync(item);
        }

        _itemRepository.Setup(r => r.GetGroupAsync(_list.Id, _categories["Dairy"].Id, It.IsAny<CancellationToken>())).ReturnsAsync(_dairy);
        _itemRepository.Setup(r => r.GetGroupAsync(_list.Id, _categories["Frozen"].Id, It.IsAny<CancellationToken>())).ReturnsAsync(_frozen);
        _itemRepository.Setup(r => r.GetGroupAsync(_list.Id, _categories["Bakery"].Id, It.IsAny<CancellationToken>())).ReturnsAsync([]);
        _itemRepository.Setup(r => r.GetGroupAsync(_list.Id, null, It.IsAny<CancellationToken>())).ReturnsAsync([]);
    }

    [Fact]
    public async Task ExecuteAsync_MoveDownWithinCategory_ReordersSavesOnceAndNotifies()
    {
        var sequence = new MockSequence();
        _itemRepository.InSequence(sequence).Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _notifier.InSequence(sequence).Setup(n => n.GroceryItemsReorderedAsync(It.IsAny<GroceryItemsReorderedEvent>())).Returns(Task.CompletedTask);

        var result = await _service.ExecuteAsync(Command(_dairy[0], "Dairy", 2), CancellationToken.None);

        Assert.Equal(["Cheese", "Butter", "Milk"], result.Value.Items.Select(i => i.Name));
        Assert.Equal([0, 1, 2], result.Value.Items.Select(i => i.Position));
        Assert.Equal((_householdId, _list.Id), (result.Value.HouseholdId, result.Value.GroceryListId));
        _itemRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        _notifier.Verify(n => n.GroceryItemsReorderedAsync(result.Value), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_MoveUpWithinCategory_ReordersTheGroup()
    {
        var result = await _service.ExecuteAsync(Command(_dairy[2], "Dairy", 0), CancellationToken.None);

        Assert.Equal(["Butter", "Milk", "Cheese"], result.Value.Items.Select(i => i.Name));
    }

    [Fact]
    public async Task ExecuteAsync_MoveToAnotherCategory_ReturnsTargetThenSourceGroup()
    {
        var result = await _service.ExecuteAsync(Command(_dairy[1], "Frozen", 1), CancellationToken.None);

        Assert.Equal(["Peas", "Cheese", "Ice cream", "Milk", "Butter"], result.Value.Items.Select(i => i.Name));
        Assert.Equal([0, 1, 2, 0, 1], result.Value.Items.Select(i => i.Position));
        Assert.Equal(["Frozen", "Frozen", "Frozen", "Dairy", "Dairy"], result.Value.Items.Select(i => i.Category));
    }

    [Fact]
    public async Task ExecuteAsync_PositionPastTheEnd_PutsTheItemLast()
    {
        var result = await _service.ExecuteAsync(Command(_dairy[0], "Frozen", 50), CancellationToken.None);

        Assert.Equal("Milk", result.Value.Items[2].Name);
        Assert.Equal(2, result.Value.Items[2].Position);
    }

    [Fact]
    public async Task ExecuteAsync_IntoEmptyCategory_PutsTheItemAtZero()
    {
        var result = await _service.ExecuteAsync(Command(_frozen[0], "Bakery", 3), CancellationToken.None);

        var moved = result.Value.Items[0];
        Assert.Equal(("Peas", "Bakery", 0), (moved.Name, moved.Category, moved.Position));
        Assert.Equal(["Peas", "Ice cream"], result.Value.Items.Select(i => i.Name));
        Assert.Equal(0, result.Value.Items[1].Position);
    }

    [Fact]
    public async Task ExecuteAsync_ToUncategorised_UsesTheNullCategoryGroup()
    {
        var result = await _service.ExecuteAsync(Command(_dairy[0], null, 0), CancellationToken.None);

        Assert.Equal(("Milk", (string?)null, 0), (result.Value.Items[0].Name, result.Value.Items[0].Category, result.Value.Items[0].Position));
        Assert.Null(_dairy[0].CategoryId);
        Assert.Equal(["Milk", "Cheese", "Butter"], result.Value.Items.Select(i => i.Name));
    }

    [Fact]
    public async Task ExecuteAsync_CategoryNotOnTheList_ReturnsNotFoundAndDoesNotSaveOrNotify()
    {
        var result = await _service.ExecuteAsync(CommandForId(_dairy[0], Guid.NewGuid(), 0), CancellationToken.None);

        Assert.Equal("GroceryCategory.NotFound", result.Error!.Code);
        Assert.Equal(_categories["Dairy"].Id, _dairy[0].CategoryId);
        _itemRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        _notifier.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ExecuteAsync_TargetCategoryDeletedConcurrently_ReturnsConflictAndDoesNotNotify()
    {
        _itemRepository.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new PersistenceConflictException("conflict", new InvalidOperationException()));

        var result = await _service.ExecuteAsync(Command(_dairy[0], "Frozen", 0), CancellationToken.None);

        Assert.Equal("GroceryCategory.Conflict", result.Error!.Code);
        _notifier.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ExecuteAsync_ListDone_ReturnsConflictAndChangesNothing()
    {
        _list.MarkDone(Guid.NewGuid(), DateTimeOffset.UtcNow);

        var result = await _service.ExecuteAsync(Command(_dairy[0], "Frozen", 0), CancellationToken.None);

        Assert.Equal("GroceryList.Done", result.Error!.Code);
        Assert.Equal((_categories["Dairy"].Id, 0), (_dairy[0].CategoryId, _dairy[0].Position));
        _itemRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        _notifier.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ExecuteAsync_ListMissing_ReturnsNotFoundAndDoesNotSaveOrNotify()
    {
        var command = new MoveGroceryItemCommand(
            new GroceryItemKey(new GroceryListKey(_householdId, Guid.NewGuid()), _dairy[0].Id),
            new MoveGroceryItemRequest { CategoryId = _categories["Dairy"].Id, Position = 0 });

        var result = await _service.ExecuteAsync(command, CancellationToken.None);

        Assert.Equal("GroceryList.NotFound", result.Error!.Code);
        _itemRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        _notifier.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ExecuteAsync_ItemMissing_ReturnsNotFoundAndDoesNotSaveOrNotify()
    {
        var command = new MoveGroceryItemCommand(
            new GroceryItemKey(new GroceryListKey(_householdId, _list.Id), Guid.NewGuid()),
            new MoveGroceryItemRequest { CategoryId = _categories["Dairy"].Id, Position = 0 });

        var result = await _service.ExecuteAsync(command, CancellationToken.None);

        Assert.Equal("GroceryItem.NotFound", result.Error!.Code);
        _itemRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        _notifier.VerifyNoOtherCalls();
    }

    private MoveGroceryItemCommand Command(GroceryItem item, string? category, int position) =>
        CommandForId(item, category is null ? null : _categories[category].Id, position);

    private MoveGroceryItemCommand CommandForId(GroceryItem item, Guid? categoryId, int position) =>
        new(
            new GroceryItemKey(new GroceryListKey(_householdId, _list.Id), item.Id),
            new MoveGroceryItemRequest { CategoryId = categoryId, Position = position });
}
