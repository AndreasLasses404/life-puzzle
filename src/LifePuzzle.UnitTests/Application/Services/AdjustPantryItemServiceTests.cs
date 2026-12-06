using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Exceptions;
using LifePuzzle.Application.Realtime;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Application.Services.AdjustPantryItem;
using LifePuzzle.Contracts.Pantry;
using LifePuzzle.Domain.Pantry;
using Moq;

namespace LifePuzzle.UnitTests.Application.Services;

public class AdjustPantryItemServiceTests
{
    private readonly Mock<IPantryItemRepository> _itemRepository = new();
    private readonly Mock<IPantryNotifier> _notifier = new();
    private readonly AdjustPantryItemService _service;
    private readonly Guid _householdId = Guid.NewGuid();
    private readonly PantryItem _item;

    public AdjustPantryItemServiceTests()
    {
        _service = new AdjustPantryItemService(
            _itemRepository.Object,
            _notifier.Object,
            new FixedTimeProvider(new DateTimeOffset(2026, 12, 6, 12, 0, 0, TimeSpan.Zero)));
        _item = PantryItem.Create(_householdId, "Eggs", 6m, "pcs", null, null, null, 2m);
        _itemRepository.Setup(r => r.GetAsync(_householdId, _item.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_item);
    }

    [Fact]
    public async Task ExecuteAsync_TakeSome_SavesAndNotifiesWithLowStock()
    {
        var result = await _service.ExecuteAsync(Command(_item.Id, -4m), CancellationToken.None);

        Assert.Equal(2m, result.Value.Quantity);
        Assert.True(result.Value.IsLowStock);
        _itemRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        _notifier.Verify(n => n.PantryItemUpdatedAsync(result.Value), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_ResponseCarriesExpiryRelativeToTheInjectedClock()
    {
        var expiring = PantryItem.Create(_householdId, "Yoghurt", 3m, "pcs", null, null, new DateOnly(2026, 12, 7), null);
        _itemRepository.Setup(r => r.GetAsync(_householdId, expiring.Id, It.IsAny<CancellationToken>())).ReturnsAsync(expiring);

        var result = await _service.ExecuteAsync(Command(expiring.Id, 1m), CancellationToken.None);

        Assert.Equal(1, result.Value.DaysUntilExpiry);
        Assert.True(result.Value.IsExpiringSoon);
    }

    [Fact]
    public async Task ExecuteAsync_ConcurrentChange_ReturnsConflictAndDoesNotNotify()
    {
        _itemRepository
            .Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new PersistenceConflictException("conflict", new InvalidOperationException()));

        var result = await _service.ExecuteAsync(Command(_item.Id, -1m), CancellationToken.None);

        Assert.Equal("PantryItem.ChangedConcurrently", result.Error!.Code);
        _notifier.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ExecuteAsync_ItemMissing_ReturnsNotFound()
    {
        var result = await _service.ExecuteAsync(Command(Guid.NewGuid(), 1m), CancellationToken.None);

        Assert.Equal("PantryItem.NotFound", result.Error!.Code);
    }

    private AdjustPantryItemCommand Command(Guid itemId, decimal delta) =>
        new(new PantryItemKey(_householdId, itemId), new AdjustPantryItemRequest { Delta = delta });
}
