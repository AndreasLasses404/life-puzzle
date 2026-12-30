using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Exceptions;
using LifePuzzle.Application.Realtime;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Application.Services.CreateGroceryCategory;
using LifePuzzle.Application.Services.DeleteGroceryCategory;
using LifePuzzle.Application.Services.ReorderGroceryCategories;
using LifePuzzle.Application.Services.UpdateGroceryCategory;
using LifePuzzle.Contracts.GroceryLists;
using LifePuzzle.Domain.GroceryLists;
using Moq;

namespace LifePuzzle.UnitTests.Application.Services;

public class GroceryCategoryServicesTests
{
    private readonly Mock<IGroceryListRepository> _listRepository = new();
    private readonly Mock<IGroceryCategoryRepository> _categoryRepository = new();
    private readonly Mock<IGroceryListNotifier> _notifier = new();
    private readonly Guid _householdId = Guid.NewGuid();
    private readonly GroceryList _list;
    private readonly GroceryListKey _key;

    public GroceryCategoryServicesTests()
    {
        _list = GroceryList.Create(_householdId, "Weekly");
        _key = new GroceryListKey(_householdId, _list.Id);
        _listRepository.Setup(r => r.GetAsync(_householdId, _list.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_list);
        SetCategories();
    }

    [Fact]
    public async Task Create_AppendsAtTheEndSavesThenNotifies()
    {
        SetCategories(Category("Bakery", 0), Category("Dairy", 1));
        var sequence = new MockSequence();
        _categoryRepository.InSequence(sequence).Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _notifier.InSequence(sequence).Setup(n => n.GroceryCategoryCreatedAsync(_householdId, It.IsAny<GroceryCategoryResponse>())).Returns(Task.CompletedTask);

        var result = await CreateService().ExecuteAsync(CreateCommand("  Frozen "), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(("Frozen", 2, _list.Id), (result.Value.Name, result.Value.Position, result.Value.GroceryListId));
        _categoryRepository.Verify(r => r.Add(It.Is<GroceryCategory>(c => c.Id == result.Value.Id)), Times.Once);
        _notifier.Verify(n => n.GroceryCategoryCreatedAsync(_householdId, result.Value), Times.Once);
    }

    [Fact]
    public async Task Create_DuplicateIgnoringCase_ReturnsConflict()
    {
        SetCategories(Category("Dairy", 0));

        var result = await CreateService().ExecuteAsync(CreateCommand("dAiRy"), CancellationToken.None);

        Assert.Equal("GroceryCategory.AlreadyExists", result.Error!.Code);
        _categoryRepository.Verify(r => r.Add(It.IsAny<GroceryCategory>()), Times.Never);
        _notifier.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Create_OnFullList_ReturnsConflict()
    {
        SetCategories(Enumerable.Range(0, GroceryCategory.MaxPerList).Select(i => Category("C" + i, i)).ToArray());

        var result = await CreateService().ExecuteAsync(CreateCommand("One more"), CancellationToken.None);

        Assert.Equal("GroceryCategory.Full", result.Error!.Code);
        _categoryRepository.Verify(r => r.Add(It.IsAny<GroceryCategory>()), Times.Never);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Create_BlankName_ReturnsValidationError(string name)
    {
        var result = await CreateService().ExecuteAsync(CreateCommand(name), CancellationToken.None);

        Assert.Equal("GroceryCategory.InvalidName", result.Error!.Code);
    }

    [Fact]
    public async Task Create_NameOverTheLimit_ReturnsValidationError()
    {
        var result = await CreateService().ExecuteAsync(CreateCommand(new string('a', GroceryCategory.MaxNameLength + 1)), CancellationToken.None);

        Assert.Equal("GroceryCategory.InvalidName", result.Error!.Code);
    }

    [Fact]
    public async Task Create_LostRaceOnUniqueIndex_ReturnsConflictWithoutNotifying()
    {
        _categoryRepository.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new PersistenceConflictException("duplicate", new InvalidOperationException()));

        var result = await CreateService().ExecuteAsync(CreateCommand("Dairy"), CancellationToken.None);

        Assert.Equal("GroceryCategory.AlreadyExists", result.Error!.Code);
        _notifier.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Create_ListMissing_ReturnsNotFound()
    {
        var result = await CreateService().ExecuteAsync(
            new CreateGroceryCategoryCommand(new GroceryListKey(_householdId, Guid.NewGuid()), new CreateGroceryCategoryRequest { Name = "Dairy" }),
            CancellationToken.None);

        Assert.Equal("GroceryList.NotFound", result.Error!.Code);
    }

    [Fact]
    public async Task Update_RenamesSavesThenNotifiesWithTheReturnedResponse()
    {
        var a = Category("Bakery", 0);
        var b = Category("Dairy", 1);
        SetCategories(a, b);
        SetCategory(b);
        var sequence = new MockSequence();
        _categoryRepository.InSequence(sequence).Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _notifier.InSequence(sequence).Setup(n => n.GroceryCategoryUpdatedAsync(_householdId, It.IsAny<GroceryCategoryResponse>())).Returns(Task.CompletedTask);

        var result = await UpdateService().ExecuteAsync(UpdateCommand(b.Id, "  Milk products "), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal((b.Id, _list.Id, "Milk products", 1), (result.Value.Id, result.Value.GroceryListId, result.Value.Name, result.Value.Position));
        Assert.Equal("Milk products", b.Name);
        _notifier.Verify(n => n.GroceryCategoryUpdatedAsync(_householdId, result.Value), Times.Once);
        _notifier.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Update_DuplicateOfAnotherCategoryIgnoringCase_ReturnsConflictAndChangesNothing()
    {
        var a = Category("Bakery", 0);
        var b = Category("Dairy", 1);
        SetCategories(a, b);
        SetCategory(b);

        var result = await UpdateService().ExecuteAsync(UpdateCommand(b.Id, " bAKERY "), CancellationToken.None);

        Assert.Equal("GroceryCategory.AlreadyExists", result.Error!.Code);
        Assert.Equal("Dairy", b.Name);
        _categoryRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        _notifier.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Update_NewCapitalisationOfItsOwnName_Succeeds()
    {
        var a = Category("dairy", 0);
        SetCategories(a);
        SetCategory(a);

        var result = await UpdateService().ExecuteAsync(UpdateCommand(a.Id, "Dairy"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Dairy", a.Name);
        _categoryRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        _notifier.Verify(n => n.GroceryCategoryUpdatedAsync(_householdId, result.Value), Times.Once);
    }

    [Fact]
    public async Task Update_ToTheCurrentName_ReturnsItWithoutSavingOrNotifying()
    {
        var a = Category("Dairy", 2);
        SetCategories(a);
        SetCategory(a);

        var result = await UpdateService().ExecuteAsync(UpdateCommand(a.Id, " Dairy "), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(("Dairy", 2, a.Id), (result.Value.Name, result.Value.Position, result.Value.Id));
        _categoryRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        _notifier.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Update_LostRaceOnUniqueIndex_ReturnsConflictWithoutNotifying()
    {
        var a = Category("Dairy", 0);
        SetCategories(a);
        SetCategory(a);
        _categoryRepository.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new PersistenceConflictException("duplicate", new InvalidOperationException()));

        var result = await UpdateService().ExecuteAsync(UpdateCommand(a.Id, "Bakery"), CancellationToken.None);

        Assert.Equal("GroceryCategory.AlreadyExists", result.Error!.Code);
        _notifier.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("NAME_TOO_LONG")]
    public async Task Update_InvalidName_ReturnsValidationError(string name)
    {
        var a = Category("Dairy", 0);
        SetCategories(a);
        SetCategory(a);

        var result = await UpdateService().ExecuteAsync(
            UpdateCommand(a.Id, name == "NAME_TOO_LONG" ? new string('a', GroceryCategory.MaxNameLength + 1) : name),
            CancellationToken.None);

        Assert.Equal("GroceryCategory.InvalidName", result.Error!.Code);
        Assert.Equal("Dairy", a.Name);
        _categoryRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        _notifier.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Update_ListMissing_ReturnsNotFound()
    {
        var command = new UpdateGroceryCategoryCommand(
            new GroceryCategoryKey(new GroceryListKey(_householdId, Guid.NewGuid()), Guid.NewGuid()),
            new UpdateGroceryCategoryRequest { Name = "Dairy" });

        var result = await UpdateService().ExecuteAsync(command, CancellationToken.None);

        Assert.Equal("GroceryList.NotFound", result.Error!.Code);
    }

    [Fact]
    public async Task Update_CategoryMissing_ReturnsNotFound()
    {
        var result = await UpdateService().ExecuteAsync(UpdateCommand(Guid.NewGuid(), "Dairy"), CancellationToken.None);

        Assert.Equal("GroceryCategory.NotFound", result.Error!.Code);
        _notifier.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Delete_EmptyCategory_KeepsRemainingOrderDenseSavesThenNotifies()
    {
        var a = Category("A", 0);
        var b = Category("B", 1);
        var c = Category("C", 2);
        SetCategories(a, b, c);
        _categoryRepository.Setup(r => r.GetAsync(_list.Id, b.Id, It.IsAny<CancellationToken>())).ReturnsAsync(b);
        var sequence = new MockSequence();
        _categoryRepository.InSequence(sequence).Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _notifier.InSequence(sequence).Setup(n => n.GroceryCategoryDeletedAsync(It.IsAny<GroceryCategoryDeletedEvent>())).Returns(Task.CompletedTask);

        var result = await DeleteService().ExecuteAsync(new GroceryCategoryKey(_key, b.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal((0, 1), (a.Position, c.Position));
        _categoryRepository.Verify(r => r.Remove(b), Times.Once);
        _notifier.Verify(n => n.GroceryCategoryDeletedAsync(new GroceryCategoryDeletedEvent(_householdId, _list.Id, b.Id)), Times.Once);
    }

    [Fact]
    public async Task Delete_CategoryWithItems_ReturnsConflict()
    {
        var a = Category("A", 0);
        _categoryRepository.Setup(r => r.GetAsync(_list.Id, a.Id, It.IsAny<CancellationToken>())).ReturnsAsync(a);
        _categoryRepository.Setup(r => r.HasItemsAsync(a.Id, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var result = await DeleteService().ExecuteAsync(new GroceryCategoryKey(_key, a.Id), CancellationToken.None);

        Assert.Equal("GroceryCategory.NotEmpty", result.Error!.Code);
        _categoryRepository.Verify(r => r.Remove(It.IsAny<GroceryCategory>()), Times.Never);
        _notifier.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Delete_ItemAddedConcurrently_ReturnsConflict()
    {
        var a = Category("A", 0);
        _categoryRepository.Setup(r => r.GetAsync(_list.Id, a.Id, It.IsAny<CancellationToken>())).ReturnsAsync(a);
        _categoryRepository.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new PersistenceConflictException("fk", new InvalidOperationException()));

        var result = await DeleteService().ExecuteAsync(new GroceryCategoryKey(_key, a.Id), CancellationToken.None);

        Assert.Equal("GroceryCategory.NotEmpty", result.Error!.Code);
        _notifier.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Delete_UnknownCategory_ReturnsNotFound()
    {
        var result = await DeleteService().ExecuteAsync(new GroceryCategoryKey(_key, Guid.NewGuid()), CancellationToken.None);

        Assert.Equal("GroceryCategory.NotFound", result.Error!.Code);
    }

    [Fact]
    public async Task Reorder_StoresOrderAndNotifiesWithTheOrderedCategories()
    {
        var a = Category("A", 0);
        var b = Category("B", 1);
        var c = Category("C", 2);
        SetCategories(a, b, c);

        var result = await ReorderService().ExecuteAsync(ReorderCommand(c.Id, a.Id, b.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(new[] { "C", "A", "B" }, result.Value.Select(x => x.Name));
        Assert.Equal(new[] { 0, 1, 2 }, result.Value.Select(x => x.Position));
        Assert.Equal((1, 2, 0), (a.Position, b.Position, c.Position));
        _categoryRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        _notifier.Verify(
            n => n.GroceryCategoriesReorderedAsync(It.Is<GroceryCategoriesReorderedEvent>(e =>
                e.HouseholdId == _householdId && e.GroceryListId == _list.Id && e.Categories.SequenceEqual(result.Value))),
            Times.Once);
    }

    [Fact]
    public async Task Reorder_EmptyListWithEmptyOrder_Succeeds()
    {
        var result = await ReorderService().ExecuteAsync(ReorderCommand(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
    }

    [Fact]
    public async Task Reorder_MismatchedIds_ReturnsConflictAndChangesNothing()
    {
        var a = Category("A", 0);
        var b = Category("B", 1);
        SetCategories(a, b);

        foreach (var ids in new[]
        {
            new[] { a.Id },
            new[] { a.Id, b.Id, Guid.NewGuid() },
            new[] { a.Id, Guid.NewGuid() },
            new[] { a.Id, a.Id },
        })
        {
            var result = await ReorderService().ExecuteAsync(ReorderCommand(ids), CancellationToken.None);

            Assert.Equal("GroceryCategory.OrderMismatch", result.Error!.Code);
        }

        Assert.Equal((0, 1), (a.Position, b.Position));
        _categoryRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        _notifier.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Reorder_ListMissing_ReturnsNotFound()
    {
        var result = await ReorderService().ExecuteAsync(
            new ReorderGroceryCategoriesCommand(new GroceryListKey(_householdId, Guid.NewGuid()), new ReorderGroceryCategoriesRequest()),
            CancellationToken.None);

        Assert.Equal("GroceryList.NotFound", result.Error!.Code);
    }

    private CreateGroceryCategoryService CreateService() => new(_listRepository.Object, _categoryRepository.Object, _notifier.Object);

    private UpdateGroceryCategoryService UpdateService() => new(_listRepository.Object, _categoryRepository.Object, _notifier.Object);

    private UpdateGroceryCategoryCommand UpdateCommand(Guid categoryId, string name) =>
        new(new GroceryCategoryKey(_key, categoryId), new UpdateGroceryCategoryRequest { Name = name });

    private void SetCategory(GroceryCategory category) =>
        _categoryRepository.Setup(r => r.GetAsync(_list.Id, category.Id, It.IsAny<CancellationToken>())).ReturnsAsync(category);

    private DeleteGroceryCategoryService DeleteService() => new(_listRepository.Object, _categoryRepository.Object, _notifier.Object);

    private ReorderGroceryCategoriesService ReorderService() => new(_listRepository.Object, _categoryRepository.Object, _notifier.Object);

    private CreateGroceryCategoryCommand CreateCommand(string name) => new(_key, new CreateGroceryCategoryRequest { Name = name });

    private ReorderGroceryCategoriesCommand ReorderCommand(params Guid[] ids) => new(_key, new ReorderGroceryCategoriesRequest { CategoryIds = ids });

    private GroceryCategory Category(string name, int position) => GroceryCategory.Create(_list.Id, name, position);

    private void SetCategories(params GroceryCategory[] categories) =>
        _categoryRepository.Setup(r => r.GetByListAsync(_list.Id, It.IsAny<CancellationToken>())).ReturnsAsync(categories);
}
