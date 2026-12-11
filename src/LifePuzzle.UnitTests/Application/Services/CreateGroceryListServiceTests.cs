using LifePuzzle.Application.Realtime;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Application.Services.CreateGroceryList;
using LifePuzzle.Contracts.GroceryLists;
using LifePuzzle.Domain.GroceryLists;
using Moq;

namespace LifePuzzle.UnitTests.Application.Services;

public class CreateGroceryListServiceTests
{
    private readonly Mock<IGroceryListRepository> _listRepository = new();
    private readonly Mock<IGroceryCategoryRepository> _categoryRepository = new();
    private readonly Mock<IGroceryItemRepository> _itemRepository = new();
    private readonly Mock<IGroceryListNotifier> _notifier = new();
    private readonly CreateGroceryListService _service;
    private readonly Guid _householdId = Guid.NewGuid();

    public CreateGroceryListServiceTests()
    {
        _service = new CreateGroceryListService(_listRepository.Object, _categoryRepository.Object, _itemRepository.Object, _notifier.Object);
    }

    [Fact]
    public async Task ExecuteAsync_WithoutSource_CreatesEmptyListAndNotifiesOnce()
    {
        var result = await _service.ExecuteAsync(Command("Weekly", null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Weekly", result.Value.Name);
        _listRepository.Verify(r => r.GetAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        _itemRepository.Verify(r => r.Add(It.IsAny<GroceryItem>()), Times.Never);
        _listRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        _notifier.Verify(n => n.GroceryListCreatedAsync(result.Value), Times.Once);
        _notifier.Verify(n => n.GroceryItemCreatedAsync(It.IsAny<Guid>(), It.IsAny<GroceryItemResponse>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_UnknownSource_FailsWithoutCreatingAnything()
    {
        var sourceId = Guid.NewGuid();
        _listRepository.Setup(r => r.GetAsync(_householdId, sourceId, It.IsAny<CancellationToken>())).ReturnsAsync((GroceryList?)null);

        var result = await _service.ExecuteAsync(Command("Copy", sourceId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("GroceryList.CopySourceNotFound", result.Error!.Code);
        _listRepository.Verify(r => r.Add(It.IsAny<GroceryList>()), Times.Never);
        _itemRepository.Verify(r => r.Add(It.IsAny<GroceryItem>()), Times.Never);
        _listRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        _notifier.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ExecuteAsync_BlankName_DoesNotLookUpTheSource()
    {
        await Assert.ThrowsAnyAsync<Exception>(() => _service.ExecuteAsync(Command(" ", Guid.NewGuid()), CancellationToken.None));

        _listRepository.Verify(r => r.GetAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_WithSource_CopiesItemsUntickedWithoutShopper()
    {
        var source = GroceryList.Create(_householdId, "Last week");
        source.SetShopper(Guid.NewGuid());
        var dairy = GroceryCategory.Create(source.Id, "Dairy", 0);
        var pantryId = Guid.NewGuid();
        var ticked = GroceryItem.Create(source.Id, "Milk", "2 l", dairy, new PantryLink(pantryId, 2.5m));
        ticked.Update("Milk", "2 l", isChecked: true, dairy, new PantryLink(pantryId, 2.5m));
        var plain = GroceryItem.Create(source.Id, "Candles", null);
        SetupSource(source, [dairy], ticked, plain);
        var added = new List<GroceryItem>();
        _itemRepository.Setup(r => r.Add(It.IsAny<GroceryItem>())).Callback<GroceryItem>(added.Add);
        var addedCategories = new List<GroceryCategory>();
        _categoryRepository.Setup(r => r.Add(It.IsAny<GroceryCategory>())).Callback<GroceryCategory>(addedCategories.Add);

        var result = await _service.ExecuteAsync(Command("This week", source.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value.ShopperMemberId);
        Assert.NotEqual(source.Id, result.Value.Id);
        Assert.Equal(2, added.Count);
        Assert.All(added, i => Assert.Equal(result.Value.Id, i.GroceryListId));
        Assert.All(added, i => Assert.False(i.IsChecked));
        Assert.DoesNotContain(added, i => i.Id == ticked.Id || i.Id == plain.Id);
        Assert.Equal(["Milk", "Candles"], added.Select(i => i.Name));
        Assert.Equal("2 l", added[0].Quantity);
        var dairyCopy = Assert.Single(addedCategories);
        Assert.NotEqual(dairy.Id, dairyCopy.Id);
        Assert.Equal(result.Value.Id, dairyCopy.GroceryListId);
        Assert.Equal("Dairy", dairyCopy.Name);
        Assert.Same(dairyCopy, added[0].Category);
        Assert.Equal(dairyCopy.Id, added[0].CategoryId);
        Assert.Equal(pantryId, added[0].PantryItemId);
        Assert.Equal(2.5m, added[0].PantryQuantity);
        Assert.Null(added[1].PantryItemId);
        Assert.Null(added[1].Category);
        Assert.True(ticked.IsChecked);
    }

    [Fact]
    public async Task ExecuteAsync_CopiedItemIds_SortInSourceOrder()
    {
        var source = GroceryList.Create(_householdId, "Last week");
        var items = Enumerable.Range(0, 50).Select(i => GroceryItem.Create(source.Id, $"Item {i}", null)).ToArray();
        SetupSource(source, items);
        var added = new List<GroceryItem>();
        _itemRepository.Setup(r => r.Add(It.IsAny<GroceryItem>())).Callback<GroceryItem>(added.Add);

        await _service.ExecuteAsync(Command("Copy", source.Id), CancellationToken.None);

        // Npgsql sends uuids in RFC (big-endian) byte order and Postgres compares them bytewise.
        Assert.Equal(added.Select(i => i.Id).OrderBy(id => id.ToByteArray(bigEndian: true), new BytewiseComparer()), added.Select(i => i.Id));
    }

    [Fact]
    public async Task ExecuteAsync_WithSource_SavesOnceThenNotifiesListThenEachItemInOrder()
    {
        var source = GroceryList.Create(_householdId, "Last week");
        SetupSource(
            source,
            GroceryItem.Create(source.Id, "Milk", null),
            GroceryItem.Create(source.Id, "Bread", null),
            GroceryItem.Create(source.Id, "Eggs", null));
        var calls = new List<string>();
        _listRepository.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>())).Callback(() => calls.Add("save")).Returns(Task.CompletedTask);
        _notifier.Setup(n => n.GroceryListCreatedAsync(It.IsAny<GroceryListResponse>()))
            .Callback<GroceryListResponse>(_ => calls.Add("list")).Returns(Task.CompletedTask);
        _notifier.Setup(n => n.GroceryItemCreatedAsync(_householdId, It.IsAny<GroceryItemResponse>()))
            .Callback<Guid, GroceryItemResponse>((_, item) => calls.Add(item.Name)).Returns(Task.CompletedTask);

        var result = await _service.ExecuteAsync(Command("Copy", source.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(["save", "list", "Milk", "Bread", "Eggs"], calls);
        _itemRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        _listRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_WithSource_CopiesEveryCategoryInOrderAndNotifiesThemBeforeItems()
    {
        var source = GroceryList.Create(_householdId, "Last week");
        var produce = GroceryCategory.Create(source.Id, "Produce", 0);
        var unused = GroceryCategory.Create(source.Id, "Unused", 1);
        var bakery = GroceryCategory.Create(source.Id, "Bakery", 2);
        SetupSource(
            source,
            [produce, unused, bakery],
            GroceryItem.Create(source.Id, "Bread", null, bakery),
            GroceryItem.Create(source.Id, "Apples", null, produce));
        var addedCategories = new List<GroceryCategory>();
        _categoryRepository.Setup(r => r.Add(It.IsAny<GroceryCategory>())).Callback<GroceryCategory>(addedCategories.Add);
        var added = new List<GroceryItem>();
        _itemRepository.Setup(r => r.Add(It.IsAny<GroceryItem>())).Callback<GroceryItem>(added.Add);
        var calls = new List<string>();
        _notifier.Setup(n => n.GroceryListCreatedAsync(It.IsAny<GroceryListResponse>()))
            .Callback<GroceryListResponse>(_ => calls.Add("list")).Returns(Task.CompletedTask);
        _notifier.Setup(n => n.GroceryCategoryCreatedAsync(_householdId, It.IsAny<GroceryCategoryResponse>()))
            .Callback<Guid, GroceryCategoryResponse>((_, c) => calls.Add($"category {c.Name} {c.Position}")).Returns(Task.CompletedTask);
        _notifier.Setup(n => n.GroceryItemCreatedAsync(_householdId, It.IsAny<GroceryItemResponse>()))
            .Callback<Guid, GroceryItemResponse>((_, i) => calls.Add($"item {i.Name} {i.Category}")).Returns(Task.CompletedTask);

        var result = await _service.ExecuteAsync(Command("Copy", source.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(["Produce", "Unused", "Bakery"], addedCategories.Select(c => c.Name));
        Assert.Equal([0, 1, 2], addedCategories.Select(c => c.Position));
        Assert.All(addedCategories, c => Assert.Equal(result.Value.Id, c.GroceryListId));
        Assert.Equal([addedCategories[2].Id, addedCategories[0].Id], added.Select(i => i.CategoryId!.Value));
        Assert.Equal(
            ["list", "category Produce 0", "category Unused 1", "category Bakery 2", "item Bread Bakery", "item Apples Produce"],
            calls);
    }

    [Fact]
    public async Task ExecuteAsync_EmptySource_CreatesEmptyList()
    {
        var source = GroceryList.Create(_householdId, "Last week");
        SetupSource(source);

        var result = await _service.ExecuteAsync(Command("Copy", source.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        _itemRepository.Verify(r => r.Add(It.IsAny<GroceryItem>()), Times.Never);
        _notifier.Verify(n => n.GroceryListCreatedAsync(result.Value), Times.Once);
        _notifier.Verify(n => n.GroceryItemCreatedAsync(It.IsAny<Guid>(), It.IsAny<GroceryItemResponse>()), Times.Never);
        _notifier.Verify(n => n.GroceryCategoryCreatedAsync(It.IsAny<Guid>(), It.IsAny<GroceryCategoryResponse>()), Times.Never);
    }

    private void SetupSource(GroceryList source, params GroceryItem[] items) => SetupSource(source, [], items);

    private void SetupSource(GroceryList source, GroceryCategory[] categories, params GroceryItem[] items)
    {
        _categoryRepository.Setup(r => r.GetByListReadOnlyAsync(source.Id, It.IsAny<CancellationToken>())).ReturnsAsync(categories);
        _listRepository.Setup(r => r.GetAsync(_householdId, source.Id, It.IsAny<CancellationToken>())).ReturnsAsync(source);
        _itemRepository.Setup(r => r.GetByListAsync(source.Id, It.IsAny<CancellationToken>())).ReturnsAsync(items);
    }

    private CreateGroceryListCommand Command(string name, Guid? copyFrom) =>
        new(_householdId, new CreateGroceryListRequest { Name = name, CopyFromListId = copyFrom });

    private sealed class BytewiseComparer : IComparer<byte[]>
    {
        public int Compare(byte[]? x, byte[]? y) => x.AsSpan().SequenceCompareTo(y.AsSpan());
    }
}
