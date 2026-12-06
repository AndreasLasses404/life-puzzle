using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Exceptions;
using LifePuzzle.Application.Realtime;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Application.Services.PutAwayGroceryList;
using LifePuzzle.Domain.GroceryLists;
using LifePuzzle.Domain.Pantry;
using Moq;

namespace LifePuzzle.UnitTests.Application.Services;

public class PutAwayGroceryListServiceTests
{
    private readonly Mock<IGroceryListRepository> _listRepository = new();
    private readonly Mock<IGroceryItemRepository> _itemRepository = new();
    private readonly Mock<IPantryItemRepository> _pantryRepository = new();
    private readonly Mock<IGroceryListNotifier> _groceryNotifier = new();
    private readonly Mock<IPantryNotifier> _pantryNotifier = new();
    private readonly PutAwayGroceryListService _service;
    private readonly Guid _householdId = Guid.NewGuid();
    private readonly GroceryList _list;
    private readonly PantryItem _milk;

    public PutAwayGroceryListServiceTests()
    {
        _service = new PutAwayGroceryListService(
            _listRepository.Object,
            _itemRepository.Object,
            _pantryRepository.Object,
            _groceryNotifier.Object,
            _pantryNotifier.Object,
            new FixedTimeProvider(new DateTimeOffset(2026, 12, 6, 12, 0, 0, TimeSpan.Zero)));
        _list = GroceryList.Create(_householdId, "Weekly");
        _milk = PantryItem.Create(_householdId, "Milk", 1m, "l", null, null, null, 1m);
        _listRepository.Setup(r => r.GetAsync(_householdId, _list.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_list);
        _pantryRepository
            .Setup(r => r.GetManyAsync(_householdId, It.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(_milk.Id)), It.IsAny<CancellationToken>()))
            .ReturnsAsync([_milk]);
    }

    [Fact]
    public async Task ExecuteAsync_TickedItems_RestocksLinkedAndRemovesAllTicked()
    {
        var milkA = Ticked(GroceryItem.Create(_list.Id, "Milk", null, new PantryLink(_milk.Id, 2m)));
        var milkB = Ticked(GroceryItem.Create(_list.Id, "More milk", null, new PantryLink(_milk.Id, 1m)));
        var candles = Ticked(GroceryItem.Create(_list.Id, "Candles", null));
        _itemRepository.Setup(r => r.GetCheckedAsync(_list.Id, It.IsAny<CancellationToken>())).ReturnsAsync([milkA, milkB, candles]);

        var result = await _service.ExecuteAsync(new GroceryListKey(_householdId, _list.Id), CancellationToken.None);

        Assert.Equal(4m, _milk.Quantity);
        Assert.Equal(4m, Assert.Single(result.Value.RestockedPantryItems).Quantity);
        Assert.Equal([milkA.Id, milkB.Id, candles.Id], result.Value.RemovedGroceryItemIds);
        _itemRepository.Verify(r => r.RemoveRange(It.Is<IEnumerable<GroceryItem>>(items => items.Count() == 3)), Times.Once);
        _pantryNotifier.Verify(n => n.PantryItemUpdatedAsync(It.Is<LifePuzzle.Contracts.Pantry.PantryItemResponse>(p => p.Id == _milk.Id)), Times.Once);
        _groceryNotifier.Verify(n => n.GroceryItemDeletedAsync(It.IsAny<LifePuzzle.Contracts.GroceryLists.GroceryItemDeletedEvent>()), Times.Exactly(3));
    }

    [Fact]
    public async Task ExecuteAsync_NothingTicked_ChangesNothing()
    {
        _itemRepository.Setup(r => r.GetCheckedAsync(_list.Id, It.IsAny<CancellationToken>())).ReturnsAsync([]);

        var result = await _service.ExecuteAsync(new GroceryListKey(_householdId, _list.Id), CancellationToken.None);

        Assert.Empty(result.Value.RemovedGroceryItemIds);
        _itemRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_ConcurrentChange_ReturnsConflictAndDoesNotNotify()
    {
        var milk = Ticked(GroceryItem.Create(_list.Id, "Milk", null, new PantryLink(_milk.Id, 2m)));
        _itemRepository.Setup(r => r.GetCheckedAsync(_list.Id, It.IsAny<CancellationToken>())).ReturnsAsync([milk]);
        _itemRepository
            .Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new PersistenceConflictException("conflict", new InvalidOperationException()));

        var result = await _service.ExecuteAsync(new GroceryListKey(_householdId, _list.Id), CancellationToken.None);

        Assert.Equal("GroceryList.PutAwayConflict", result.Error!.Code);
        _pantryNotifier.VerifyNoOtherCalls();
        _groceryNotifier.VerifyNoOtherCalls();
    }

    private static GroceryItem Ticked(GroceryItem item)
    {
        item.Update(item.Name, item.Quantity, isChecked: true, item.PantryItemId is { } id ? new PantryLink(id, item.PantryQuantity!.Value) : null);
        return item;
    }
}
