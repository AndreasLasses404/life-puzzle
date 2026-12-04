using LifePuzzle.Application.Common;
using LifePuzzle.Application.Realtime;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Application.Services.DeleteGroceryList;
using LifePuzzle.Contracts.GroceryLists;
using LifePuzzle.Domain.GroceryLists;
using Moq;

namespace LifePuzzle.UnitTests.Application.Services;

public class DeleteGroceryListServiceTests
{
    private readonly Mock<IGroceryListRepository> _listRepository = new();
    private readonly Mock<IGroceryListNotifier> _notifier = new();
    private readonly DeleteGroceryListService _service;
    private readonly Guid _householdId = Guid.NewGuid();

    public DeleteGroceryListServiceTests()
    {
        _service = new DeleteGroceryListService(_listRepository.Object, _notifier.Object);
    }

    [Fact]
    public async Task ExecuteAsync_Existing_RemovesAndNotifiesDeletion()
    {
        var list = GroceryList.Create(_householdId, "Weekly");
        _listRepository.Setup(r => r.GetAsync(_householdId, list.Id, It.IsAny<CancellationToken>())).ReturnsAsync(list);

        var result = await _service.ExecuteAsync(new GroceryListKey(_householdId, list.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        _listRepository.Verify(r => r.Remove(list), Times.Once);
        _notifier.Verify(n => n.GroceryListDeletedAsync(new GroceryListDeletedEvent(_householdId, list.Id)), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_ListInAnotherHousehold_ReturnsNotFound()
    {
        var result = await _service.ExecuteAsync(new GroceryListKey(_householdId, Guid.NewGuid()), CancellationToken.None);

        Assert.Equal("GroceryList.NotFound", result.Error!.Code);
        _notifier.VerifyNoOtherCalls();
    }
}
