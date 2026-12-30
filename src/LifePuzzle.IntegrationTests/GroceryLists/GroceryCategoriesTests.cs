using System.Net;
using System.Net.Http.Json;
using LifePuzzle.Application.Common.Exceptions;
using LifePuzzle.Contracts.GroceryLists;
using LifePuzzle.Domain.GroceryLists;
using LifePuzzle.Domain.Households;
using LifePuzzle.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LifePuzzle.IntegrationTests.GroceryLists;

public class GroceryCategoriesTests : IClassFixture<IntegrationTestWebAppFactory>
{
    private readonly IntegrationTestWebAppFactory _factory;
    private readonly HttpClient _client;

    public GroceryCategoriesTests(IntegrationTestWebAppFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task AddCategory_ReturnsCreatedAtTheEndOfTheOrder()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);

        var dairy = await AddAsync(household.Id, list.Id, "Dairy");
        var response = await PostCategoryAsync(household.Id, list.Id, "  Bakery ");

        var bakery = await ApiClientExtensions.ReadCreatedAsync<GroceryCategoryResponse>(response);
        Assert.Equal(("Dairy", 0, list.Id), (dairy.Name, dairy.Position, dairy.GroceryListId));
        Assert.Equal(("Bakery", 1, list.Id), (bakery.Name, bakery.Position, bakery.GroceryListId));
        Assert.NotNull(response.Headers.Location);
        var fetched = await _client.GetFromJsonAsync<GroceryCategoryResponse>(response.Headers.Location);
        Assert.Equal(bakery, fetched);
    }

    [Fact]
    public async Task AddCategory_DuplicateInDifferentCase_ReturnsConflict()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        await AddAsync(household.Id, list.Id, "Dairy");

        var response = await PostCategoryAsync(household.Id, list.Id, " dAIRY ");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Single((await GetDetailAsync(household.Id, list.Id)).Categories);
    }

    [Fact]
    public async Task AddCategory_SameNameOnAnotherList_IsAllowed()
    {
        var household = await _client.CreateHouseholdAsync();
        var first = await _client.CreateGroceryListAsync(household.Id, "First");
        var second = await _client.CreateGroceryListAsync(household.Id, "Second");
        await AddAsync(household.Id, first.Id, "Dairy");

        var response = await PostCategoryAsync(household.Id, second.Id, "Dairy");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task AddCategory_ConcurrentSameName_ExactlyOneWins_NoServerError()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);

        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => PostCategoryAsync(household.Id, list.Id, "Dairy")));

        Assert.All(responses, r => Assert.True(
            r.StatusCode is HttpStatusCode.Created or HttpStatusCode.Conflict,
            $"Unexpected {(int)r.StatusCode}"));
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Single((await GetDetailAsync(household.Id, list.Id)).Categories);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("NAME_TOO_LONG")]
    public async Task AddCategory_InvalidName_ReturnsBadRequest(string name)
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);

        var response = await PostCategoryAsync(household.Id, list.Id, name == "NAME_TOO_LONG" ? new string('x', 51) : name);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AddCategory_NameOfExactlyFiftyCharacters_IsAccepted()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);

        var response = await PostCategoryAsync(household.Id, list.Id, new string('x', 50));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task AddCategory_FiftyOneth_ReturnsConflict()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        for (var i = 0; i < GroceryCategory.MaxPerList; i++)
        {
            await AddAsync(household.Id, list.Id, "Category " + i);
        }

        var response = await PostCategoryAsync(household.Id, list.Id, "One too many");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(GroceryCategory.MaxPerList, (await GetDetailAsync(household.Id, list.Id)).Categories.Count);
    }

    [Fact]
    public async Task AddCategory_ListOfAnotherHousehold_ReturnsNotFound()
    {
        var household = await _client.CreateHouseholdAsync();
        var other = await _client.CreateHouseholdAsync();
        var otherList = await _client.CreateGroceryListAsync(other.Id);

        var response = await PostCategoryAsync(household.Id, otherList.Id, "Dairy");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Empty((await GetDetailAsync(other.Id, otherList.Id)).Categories);
    }

    [Fact]
    public async Task AddCategory_UnknownList_ReturnsNotFound()
    {
        var household = await _client.CreateHouseholdAsync();

        var response = await PostCategoryAsync(household.Id, Guid.NewGuid(), "Dairy");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task RenameCategory_ReturnsTheRenamedCategory_AndItemsShowTheNewName()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        await AddAsync(household.Id, list.Id, "Bakery");
        var dairy = await AddAsync(household.Id, list.Id, "Dairy");
        await PostItemAsync(household.Id, list.Id, "Milk", "dairy");

        var response = await RenameAsync(household.Id, list.Id, dairy.Id, "  Milk products ");

        var renamed = await ApiClientExtensions.ReadOkAsync<GroceryCategoryResponse>(response);
        Assert.Equal((dairy.Id, list.Id, "Milk products", 1), (renamed.Id, renamed.GroceryListId, renamed.Name, renamed.Position));
        var detail = await GetDetailAsync(household.Id, list.Id);
        Assert.Equal("Milk products", Assert.Single(detail.Items).Category);
        Assert.Equal(["Bakery", "Milk products"], detail.Categories.Select(c => c.Name));
        var items = await _client.GetFromJsonAsync<LifePuzzle.Contracts.Common.PagedResponse<GroceryItemResponse>>($"{ListUrl(household.Id, list.Id)}/items");
        Assert.Equal("Milk products", Assert.Single(items!.Items).Category);
    }

    [Fact]
    public async Task RenameCategory_ToANewCapitalisationOfItsOwnName_Succeeds()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        var dairy = await AddAsync(household.Id, list.Id, "dairy");

        var response = await RenameAsync(household.Id, list.Id, dairy.Id, "Dairy");

        Assert.Equal("Dairy", (await ApiClientExtensions.ReadOkAsync<GroceryCategoryResponse>(response)).Name);
        Assert.Equal("Dairy", Assert.Single((await GetDetailAsync(household.Id, list.Id)).Categories).Name);
    }

    [Fact]
    public async Task RenameCategory_ToTheSameName_ReturnsTheCategoryUnchanged()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        var dairy = await AddAsync(household.Id, list.Id, "Dairy");

        var response = await RenameAsync(household.Id, list.Id, dairy.Id, " Dairy ");

        Assert.Equal(dairy, await ApiClientExtensions.ReadOkAsync<GroceryCategoryResponse>(response));
    }

    [Fact]
    public async Task RenameCategory_ToAnotherCategorysNameIgnoringCase_ReturnsConflictAndChangesNothing()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        await AddAsync(household.Id, list.Id, "Bakery");
        var dairy = await AddAsync(household.Id, list.Id, "Dairy");

        var response = await RenameAsync(household.Id, list.Id, dairy.Id, " bAKERY ");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(["Bakery", "Dairy"], (await GetDetailAsync(household.Id, list.Id)).Categories.Select(c => c.Name));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("NAME_TOO_LONG")]
    public async Task RenameCategory_InvalidName_ReturnsBadRequest(string name)
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        var dairy = await AddAsync(household.Id, list.Id, "Dairy");

        var response = await RenameAsync(household.Id, list.Id, dairy.Id, name == "NAME_TOO_LONG" ? new string('x', 51) : name);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Dairy", Assert.Single((await GetDetailAsync(household.Id, list.Id)).Categories).Name);
    }

    [Fact]
    public async Task RenameCategory_Unknown_ReturnsNotFound()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        var other = await _client.CreateGroceryListAsync(household.Id, "Other");
        var otherCategory = await AddAsync(household.Id, other.Id, "Dairy");

        var unknownCategory = await RenameAsync(household.Id, list.Id, Guid.NewGuid(), "Bakery");
        var categoryOfAnotherList = await RenameAsync(household.Id, list.Id, otherCategory.Id, "Bakery");
        var unknownList = await RenameAsync(household.Id, Guid.NewGuid(), Guid.NewGuid(), "Bakery");

        Assert.Equal(HttpStatusCode.NotFound, unknownCategory.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, categoryOfAnotherList.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknownList.StatusCode);
    }

    [Fact]
    public async Task RenameCategory_OfAnotherHouseholdsList_ReturnsNotFound()
    {
        var household = await _client.CreateHouseholdAsync();
        var other = await _client.CreateHouseholdAsync();
        var otherList = await _client.CreateGroceryListAsync(other.Id);
        var category = await AddAsync(other.Id, otherList.Id, "Dairy");

        var response = await RenameAsync(household.Id, otherList.Id, category.Id, "Bakery");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Dairy", Assert.Single((await GetDetailAsync(other.Id, otherList.Id)).Categories).Name);
    }

    [Fact]
    public async Task RenameCategory_OnADoneList_Succeeds()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        var dairy = await AddAsync(household.Id, list.Id, "Dairy");
        var done = await _client.SetGroceryListStatusAsync(household.Id, list.Id, nameof(GroceryListStatus.Done));
        Assert.Equal(HttpStatusCode.OK, done.StatusCode);

        var response = await RenameAsync(household.Id, list.Id, dairy.Id, "Bakery");

        Assert.Equal("Bakery", (await ApiClientExtensions.ReadOkAsync<GroceryCategoryResponse>(response)).Name);
    }

    [Fact]
    public async Task Detail_ShowsEmptyCategoriesInStoredOrder()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        Assert.Empty((await GetDetailAsync(household.Id, list.Id)).Categories);

        var dairy = await AddAsync(household.Id, list.Id, "Dairy");
        var bakery = await AddAsync(household.Id, list.Id, "Bakery");

        var detail = await GetDetailAsync(household.Id, list.Id);
        Assert.Equal([dairy, bakery], detail.Categories);
        Assert.Empty(detail.Items);
    }

    [Fact]
    public async Task DeleteCategory_Empty_ReturnsNoContent_AndKeepsTheRestInOrder()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        var a = await AddAsync(household.Id, list.Id, "A");
        var b = await AddAsync(household.Id, list.Id, "B");
        var c = await AddAsync(household.Id, list.Id, "C");

        var response = await _client.DeleteAsync(CategoryUrl(household.Id, list.Id, b.Id));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var categories = (await GetDetailAsync(household.Id, list.Id)).Categories;
        Assert.Equal([a.Id, c.Id], categories.Select(x => x.Id));
        Assert.Equal([0, 1], categories.Select(x => x.Position));
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(CategoryUrl(household.Id, list.Id, b.Id))).StatusCode);
    }

    [Fact]
    public async Task DeleteCategory_WithItems_ReturnsConflict_AndKeepsIt()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        await PostItemAsync(household.Id, list.Id, "Milk", "Dairy");
        var dairy = Assert.Single((await GetDetailAsync(household.Id, list.Id)).Categories);

        var response = await _client.DeleteAsync(CategoryUrl(household.Id, list.Id, dairy.Id));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var detail = await GetDetailAsync(household.Id, list.Id);
        Assert.Equal(dairy, Assert.Single(detail.Categories));
        Assert.Equal("Dairy", Assert.Single(detail.Items).Category);
    }

    [Fact]
    public async Task DeleteCategory_AfterItsItemsAreGone_ReturnsNoContent()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        var item = await PostItemAsync(household.Id, list.Id, "Milk", "Dairy");
        var dairy = Assert.Single((await GetDetailAsync(household.Id, list.Id)).Categories);
        await _client.DeleteAsync($"{ListUrl(household.Id, list.Id)}/items/{item.Id}");

        var response = await _client.DeleteAsync(CategoryUrl(household.Id, list.Id, dairy.Id));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task DeleteCategory_Unknown_ReturnsNotFound()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);

        var unknownCategory = await _client.DeleteAsync(CategoryUrl(household.Id, list.Id, Guid.NewGuid()));
        var unknownList = await _client.DeleteAsync(CategoryUrl(household.Id, Guid.NewGuid(), Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.NotFound, unknownCategory.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknownList.StatusCode);
    }

    [Fact]
    public async Task DeleteCategory_OfAnotherHouseholdsList_ReturnsNotFound()
    {
        var household = await _client.CreateHouseholdAsync();
        var other = await _client.CreateHouseholdAsync();
        var otherList = await _client.CreateGroceryListAsync(other.Id);
        var category = await AddAsync(other.Id, otherList.Id, "Dairy");

        var response = await _client.DeleteAsync(CategoryUrl(household.Id, otherList.Id, category.Id));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Single((await GetDetailAsync(other.Id, otherList.Id)).Categories);
    }

    [Fact]
    public async Task DeleteCategory_ConcurrentlyWithAnItemAdd_NeverServerErrors()
    {
        var household = await _client.CreateHouseholdAsync();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var list = await _client.CreateGroceryListAsync(household.Id, "Race " + attempt);
            var category = await AddAsync(household.Id, list.Id, "Dairy");

            var delete = _client.DeleteAsync(CategoryUrl(household.Id, list.Id, category.Id));
            var add = PostItemRawAsync(household.Id, list.Id, "Milk", "Dairy");
            var deleted = await delete;
            var added = await add;

            Assert.True(deleted.StatusCode is HttpStatusCode.NoContent or HttpStatusCode.Conflict, $"Delete: {(int)deleted.StatusCode}");
            Assert.True(added.StatusCode is HttpStatusCode.Created or HttpStatusCode.Conflict, $"Add: {(int)added.StatusCode}");
        }
    }

    [Fact]
    public async Task Reorder_StoresTheOrder_AndDetailReflectsIt()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        var a = await AddAsync(household.Id, list.Id, "A");
        var b = await AddAsync(household.Id, list.Id, "B");
        var c = await AddAsync(household.Id, list.Id, "C");

        var response = await ReorderAsync(household.Id, list.Id, c.Id, a.Id, b.Id);

        var ordered = await ApiClientExtensions.ReadOkAsync<List<GroceryCategoryResponse>>(response);
        Assert.Equal(["C", "A", "B"], ordered.Select(x => x.Name));
        Assert.Equal([0, 1, 2], ordered.Select(x => x.Position));
        var detail = await GetDetailAsync(household.Id, list.Id);
        Assert.Equal(ordered, detail.Categories);
        var next = await AddAsync(household.Id, list.Id, "D");
        Assert.Equal(3, next.Position);
    }

    [Fact]
    public async Task Reorder_WithMismatchedIds_ReturnsConflict_AndChangesNothing()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        var a = await AddAsync(household.Id, list.Id, "A");
        var b = await AddAsync(household.Id, list.Id, "B");

        var missing = await ReorderAsync(household.Id, list.Id, a.Id);
        var extra = await ReorderAsync(household.Id, list.Id, b.Id, a.Id, Guid.NewGuid());
        var unknown = await ReorderAsync(household.Id, list.Id, a.Id, Guid.NewGuid());
        var duplicate = await ReorderAsync(household.Id, list.Id, a.Id, a.Id);

        Assert.All([missing, extra, unknown, duplicate], r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
        Assert.Equal([a, b], (await GetDetailAsync(household.Id, list.Id)).Categories);
    }

    [Fact]
    public async Task Reorder_UnknownList_ReturnsNotFound()
    {
        var household = await _client.CreateHouseholdAsync();

        var response = await ReorderAsync(household.Id, Guid.NewGuid());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Reorder_ListWithoutCategoriesAndNoIds_ReturnsEmptyList()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);

        var response = await ReorderAsync(household.Id, list.Id);

        Assert.Empty(await ApiClientExtensions.ReadOkAsync<List<GroceryCategoryResponse>>(response));
    }

    [Fact]
    public async Task CreateItem_WithNewCategoryName_AutoCreatesItAtTheEnd()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        await AddAsync(household.Id, list.Id, "Bakery");

        var item = await PostItemAsync(household.Id, list.Id, "Milk", "  Dairy ");

        Assert.Equal("Dairy", item.Category);
        var detail = await GetDetailAsync(household.Id, list.Id);
        Assert.Equal([("Bakery", 0), ("Dairy", 1)], detail.Categories.Select(c => (c.Name, c.Position)));
        Assert.Equal("Dairy", Assert.Single(detail.Items).Category);
    }

    [Fact]
    public async Task CreateItem_WithDifferentlyCasedExistingName_LinksToTheExistingCategory()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        var dairy = await AddAsync(household.Id, list.Id, "Dairy");

        var item = await PostItemAsync(household.Id, list.Id, "Milk", "dAIRY");

        Assert.Equal("Dairy", item.Category);
        Assert.Equal(dairy, Assert.Single((await GetDetailAsync(household.Id, list.Id)).Categories));
        Assert.Equal("Dairy", (await _client.GetFromJsonAsync<GroceryItemResponse>($"{ListUrl(household.Id, list.Id)}/items/{item.Id}"))!.Category);
    }

    [Fact]
    public async Task CreateItem_ManyItemsSameNewCategoryInParallel_NeverServerErrorsAndCreatesOneCategory()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);

        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(i => PostItemRawAsync(household.Id, list.Id, "Item " + i, "Dairy")));

        Assert.All(responses, r => Assert.True(
            r.StatusCode is HttpStatusCode.Created or HttpStatusCode.Conflict,
            $"Unexpected {(int)r.StatusCode}"));
        Assert.Contains(responses, r => r.StatusCode == HttpStatusCode.Created);
        var detail = await GetDetailAsync(household.Id, list.Id);
        Assert.Equal("Dairy", Assert.Single(detail.Categories).Name);
        Assert.Equal(responses.Count(r => r.StatusCode == HttpStatusCode.Created), detail.Items.Count);
    }

    [Fact]
    public async Task UpdateItem_WithNewCategoryName_AutoCreatesIt_AndOldCategoryStaysEvenIfEmpty()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        var item = await PostItemAsync(household.Id, list.Id, "Milk", "Dairy");

        var response = await _client.PutAsJsonAsync(
            $"{ListUrl(household.Id, list.Id)}/items/{item.Id}",
            new UpdateGroceryItemRequest { Name = "Milk", Category = "Chilled" });

        Assert.Equal("Chilled", (await ApiClientExtensions.ReadOkAsync<GroceryItemResponse>(response)).Category);
        var detail = await GetDetailAsync(household.Id, list.Id);
        Assert.Equal([("Dairy", 0), ("Chilled", 1)], detail.Categories.Select(c => (c.Name, c.Position)));
    }

    [Fact]
    public async Task UpdateItem_WithDifferentlyCasedExistingName_LinksToTheExistingCategory()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        await AddAsync(household.Id, list.Id, "Dairy");
        var item = await _client.CreateGroceryItemAsync(household.Id, list.Id, "Milk");

        var response = await _client.PutAsJsonAsync(
            $"{ListUrl(household.Id, list.Id)}/items/{item.Id}",
            new UpdateGroceryItemRequest { Name = "Milk", Category = "DAIRY" });

        Assert.Equal("Dairy", (await ApiClientExtensions.ReadOkAsync<GroceryItemResponse>(response)).Category);
        Assert.Single((await GetDetailAsync(household.Id, list.Id)).Categories);
    }

    [Fact]
    public async Task CreateItem_WithUnknownCategoryOnAListWithFiftyCategories_ReturnsConflictAndCreatesNothing()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        for (var i = 0; i < GroceryCategory.MaxPerList; i++)
        {
            await AddAsync(household.Id, list.Id, "Category " + i);
        }

        var response = await PostItemRawAsync(household.Id, list.Id, "Milk", "One too many");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var detail = await GetDetailAsync(household.Id, list.Id);
        Assert.Empty(detail.Items);
        Assert.Equal(GroceryCategory.MaxPerList, detail.Categories.Count);

        var existing = await PostItemRawAsync(household.Id, list.Id, "Milk", "category 3");
        Assert.Equal(HttpStatusCode.Created, existing.StatusCode);
    }

    [Fact]
    public async Task DeleteList_RemovesItsCategoriesAndItems()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        await PostItemAsync(household.Id, list.Id, "Milk", "Dairy");
        await AddAsync(household.Id, list.Id, "Bakery");

        var response = await _client.DeleteAsync(ListUrl(household.Id, list.Id));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await dbContext.GroceryCategories.AnyAsync(c => c.GroceryListId == list.Id));
        Assert.False(await dbContext.GroceryItems.AnyAsync(i => i.GroceryListId == list.Id));
    }

    [Fact]
    public async Task Database_RejectsDuplicateNormalizedNamesOnTheSameList()
    {
        var (listId, _) = await SeedListWithCategoryAsync();
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        dbContext.GroceryCategories.Add(GroceryCategory.Create(listId, "dairy", 5));

        await Assert.ThrowsAsync<PersistenceConflictException>(() => dbContext.SaveChangesAsync());
    }

    [Fact]
    public async Task Database_DeletingACategoryThatGainedAnItemMeanwhile_IsAConflict()
    {
        var (listId, categoryId) = await SeedListWithCategoryAsync();
        using var deleting = _factory.Services.CreateScope();
        using var adding = _factory.Services.CreateScope();
        var deletingContext = deleting.ServiceProvider.GetRequiredService<AppDbContext>();
        var addingContext = adding.ServiceProvider.GetRequiredService<AppDbContext>();
        var toDelete = await deletingContext.GroceryCategories.SingleAsync(c => c.Id == categoryId);
        var toLink = await addingContext.GroceryCategories.SingleAsync(c => c.Id == categoryId);
        addingContext.GroceryItems.Add(GroceryItem.Create(listId, "Milk", null, toLink));
        await addingContext.SaveChangesAsync();

        deletingContext.GroceryCategories.Remove(toDelete);

        await Assert.ThrowsAsync<PersistenceConflictException>(() => deletingContext.SaveChangesAsync());
    }

    [Fact]
    public async Task Database_LinkingAnItemToACategoryDeletedMeanwhile_IsAConflict()
    {
        var (listId, categoryId) = await SeedListWithCategoryAsync();
        using var deleting = _factory.Services.CreateScope();
        using var adding = _factory.Services.CreateScope();
        var deletingContext = deleting.ServiceProvider.GetRequiredService<AppDbContext>();
        var addingContext = adding.ServiceProvider.GetRequiredService<AppDbContext>();
        var toLink = await addingContext.GroceryCategories.SingleAsync(c => c.Id == categoryId);
        deletingContext.GroceryCategories.Remove(await deletingContext.GroceryCategories.SingleAsync(c => c.Id == categoryId));
        await deletingContext.SaveChangesAsync();

        addingContext.GroceryItems.Add(GroceryItem.Create(listId, "Milk", null, toLink));

        await Assert.ThrowsAsync<PersistenceConflictException>(() => addingContext.SaveChangesAsync());
    }

    private async Task<(Guid ListId, Guid CategoryId)> SeedListWithCategoryAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var household = Household.Create("Seed " + Guid.NewGuid().ToString("N"));
        var list = GroceryList.Create(household.Id, "Weekly");
        var category = GroceryCategory.Create(list.Id, "Dairy", 0);
        dbContext.Households.Add(household);
        dbContext.GroceryLists.Add(list);
        dbContext.GroceryCategories.Add(category);
        await dbContext.SaveChangesAsync();
        return (list.Id, category.Id);
    }

    private async Task<GroceryCategoryResponse> AddAsync(Guid householdId, Guid listId, string name) =>
        await ApiClientExtensions.ReadCreatedAsync<GroceryCategoryResponse>(await PostCategoryAsync(householdId, listId, name));

    private Task<HttpResponseMessage> PostCategoryAsync(Guid householdId, Guid listId, string name) =>
        _client.PostAsJsonAsync($"{ListUrl(householdId, listId)}/categories", new CreateGroceryCategoryRequest { Name = name });

    private Task<HttpResponseMessage> RenameAsync(Guid householdId, Guid listId, Guid categoryId, string name) =>
        _client.PutAsJsonAsync(CategoryUrl(householdId, listId, categoryId), new UpdateGroceryCategoryRequest { Name = name });

    private Task<HttpResponseMessage> ReorderAsync(Guid householdId, Guid listId, params Guid[] categoryIds) =>
        _client.PutAsJsonAsync($"{ListUrl(householdId, listId)}/categories/order", new ReorderGroceryCategoriesRequest { CategoryIds = categoryIds });

    private async Task<GroceryItemResponse> PostItemAsync(Guid householdId, Guid listId, string name, string? category) =>
        await ApiClientExtensions.ReadCreatedAsync<GroceryItemResponse>(await PostItemRawAsync(householdId, listId, name, category));

    private Task<HttpResponseMessage> PostItemRawAsync(Guid householdId, Guid listId, string name, string? category) =>
        _client.PostAsJsonAsync($"{ListUrl(householdId, listId)}/items", new CreateGroceryItemRequest { Name = name, Category = category });

    private async Task<GroceryListDetailResponse> GetDetailAsync(Guid householdId, Guid listId) =>
        (await _client.GetFromJsonAsync<GroceryListDetailResponse>(ListUrl(householdId, listId)))!;

    private static string ListUrl(Guid householdId, Guid listId) => $"/api/households/{householdId}/grocery-lists/{listId}";

    private static string CategoryUrl(Guid householdId, Guid listId, Guid categoryId) => $"{ListUrl(householdId, listId)}/categories/{categoryId}";
}
