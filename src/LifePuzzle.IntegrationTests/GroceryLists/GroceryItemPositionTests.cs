using System.Net;
using System.Net.Http.Json;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.GroceryLists;
using LifePuzzle.IntegrationTests.Auth;

namespace LifePuzzle.IntegrationTests.GroceryLists;

public class GroceryItemPositionTests : IClassFixture<IntegrationTestWebAppFactory>
{
    private readonly IntegrationTestWebAppFactory _factory;
    private readonly HttpClient _client;

    public GroceryItemPositionTests(IntegrationTestWebAppFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task CreateItems_AppendsToTheEndOfEachCategoryGroup()
    {
        var (householdId, listId) = await NewListAsync();

        var milk = await AddAsync(householdId, listId, "Milk", "Dairy");
        var peas = await AddAsync(householdId, listId, "Peas", "Frozen");
        var cheese = await AddAsync(householdId, listId, "Cheese", "Dairy");
        var candles = await AddAsync(householdId, listId, "Candles", null);
        var napkins = await AddAsync(householdId, listId, "Napkins", null);

        Assert.Equal([0, 0, 1, 0, 1], new[] { milk, peas, cheese, candles, napkins }.Select(i => i.Position));
    }

    [Fact]
    public async Task UpdateItem_ChangingCategory_MovesItToTheEndOfTheNewCategory()
    {
        var (householdId, listId) = await NewListAsync();
        await AddAsync(householdId, listId, "Milk", "Dairy");
        await AddAsync(householdId, listId, "Cheese", "Dairy");
        var peas = await AddAsync(householdId, listId, "Peas", "Frozen");

        var response = await _client.PutAsJsonAsync(
            $"{ListUrl(householdId, listId)}/items/{peas.Id}",
            new UpdateGroceryItemRequest { Name = "Peas", Category = "Dairy" });

        Assert.Equal(2, (await ApiClientExtensions.ReadOkAsync<GroceryItemResponse>(response)).Position);
    }

    [Fact]
    public async Task UpdateItem_SameCategory_KeepsItsPosition()
    {
        var (householdId, listId) = await NewListAsync();
        await AddAsync(householdId, listId, "Milk", "Dairy");
        var cheese = await AddAsync(householdId, listId, "Cheese", "Dairy");

        var response = await _client.PutAsJsonAsync(
            $"{ListUrl(householdId, listId)}/items/{cheese.Id}",
            new UpdateGroceryItemRequest { Name = "Brie", Category = "Dairy", IsChecked = true });

        Assert.Equal(1, (await ApiClientExtensions.ReadOkAsync<GroceryItemResponse>(response)).Position);
    }

    [Fact]
    public async Task ImportLowStock_AddsConsecutivePositionsAtTheEndOfTheUncategorisedGroup()
    {
        var household = await _client.CreateHouseholdAsync();
        await _client.CreatePantryItemAsync(household.Id, "Milk", 0m, lowStockThreshold: 1m);
        await _client.CreatePantryItemAsync(household.Id, "Eggs", 0m, lowStockThreshold: 1m);
        var list = await _client.CreateGroceryListAsync(household.Id);
        await AddAsync(household.Id, list.Id, "Candles", null);
        await AddAsync(household.Id, list.Id, "Bread", "Bakery");

        var response = await _client.PostAsync($"{ListUrl(household.Id, list.Id)}/low-stock-imports", content: null);

        var import = await ApiClientExtensions.ReadOkAsync<LowStockImportResponse>(response);
        Assert.Equal([1, 2], import.AddedItems.Select(i => i.Position).Order());
    }

    [Fact]
    public async Task Move_WithinCategory_ReturnsTheGroupInTheNewOrder_AndPersistsIt()
    {
        var (householdId, listId) = await NewListAsync();
        var milk = await AddAsync(householdId, listId, "Milk", "Dairy");
        await AddAsync(householdId, listId, "Cheese", "Dairy");
        await AddAsync(householdId, listId, "Butter", "Dairy");

        var response = await MoveAsync(_client, householdId, listId, milk.Id, "Dairy", 2);

        var body = await ApiClientExtensions.ReadOkAsync<GroceryItemsReorderedEvent>(response);
        Assert.Equal((householdId, listId), (body.HouseholdId, body.GroceryListId));
        Assert.Equal(["Cheese", "Butter", "Milk"], body.Items.Select(i => i.Name));
        Assert.Equal([0, 1, 2], body.Items.Select(i => i.Position));
        Assert.Equal(["Cheese", "Butter", "Milk"], (await ReadDetailAsync(householdId, listId)).Items.Select(i => i.Name));
    }

    [Fact]
    public async Task Move_ToAnotherCategory_RenumbersBothGroups_AndPersistsThem()
    {
        var (householdId, listId) = await NewListAsync();
        await AddAsync(householdId, listId, "Milk", "Dairy");
        var cheese = await AddAsync(householdId, listId, "Cheese", "Dairy");
        await AddAsync(householdId, listId, "Butter", "Dairy");
        await AddAsync(householdId, listId, "Peas", "Frozen");
        await AddAsync(householdId, listId, "Ice cream", "Frozen");

        var response = await MoveAsync(_client, householdId, listId, cheese.Id, "Frozen", 1);

        var body = await ApiClientExtensions.ReadOkAsync<GroceryItemsReorderedEvent>(response);
        Assert.Equal(["Peas", "Cheese", "Ice cream", "Milk", "Butter"], body.Items.Select(i => i.Name));
        Assert.Equal([0, 1, 2, 0, 1], body.Items.Select(i => i.Position));
        var detail = await ReadDetailAsync(householdId, listId);
        Assert.Equal(
            [("Dairy", "Milk", 0), ("Dairy", "Butter", 1), ("Frozen", "Peas", 0), ("Frozen", "Cheese", 1), ("Frozen", "Ice cream", 2)],
            detail.Items.Select(i => (i.Category!, i.Name, i.Position)).OrderBy(t => t.Item1).ThenBy(t => t.Item3));
    }

    [Fact]
    public async Task Move_PositionPastTheEnd_PutsTheItemLast()
    {
        var (householdId, listId) = await NewListAsync();
        var milk = await AddAsync(householdId, listId, "Milk", "Dairy");
        await AddAsync(householdId, listId, "Cheese", "Dairy");
        await AddAsync(householdId, listId, "Peas", "Frozen");

        var response = await MoveAsync(_client, householdId, listId, milk.Id, "Frozen", 100);

        var body = await ApiClientExtensions.ReadOkAsync<GroceryItemsReorderedEvent>(response);
        Assert.Equal(["Peas", "Milk", "Cheese"], body.Items.Select(i => i.Name));
        Assert.Equal(1, body.Items[1].Position);
    }

    [Fact]
    public async Task Move_IntoEmptyCategory_AndToUncategorised_Works()
    {
        var (householdId, listId) = await NewListAsync();
        var milk = await AddAsync(householdId, listId, "Milk", "Dairy");
        var candles = await AddAsync(householdId, listId, "Candles", null);

        var intoEmpty = await ApiClientExtensions.ReadOkAsync<GroceryItemsReorderedEvent>(
            await MoveAsync(_client, householdId, listId, milk.Id, "Snacks", 0));
        var toNull = await ApiClientExtensions.ReadOkAsync<GroceryItemsReorderedEvent>(
            await MoveAsync(_client, householdId, listId, milk.Id, null, 0));

        Assert.Equal(("Milk", "Snacks", 0), (intoEmpty.Items[0].Name, intoEmpty.Items[0].Category, intoEmpty.Items[0].Position));
        Assert.Equal(["Milk", "Candles"], toNull.Items.Select(i => i.Name));
        Assert.Equal([0, 1], toNull.Items.Select(i => i.Position));
        Assert.All(toNull.Items, i => Assert.Null(i.Category));
        Assert.Equal(candles.Id, toNull.Items[1].Id);
        var paged = await _client.GetFromJsonAsync<PagedResponse<GroceryItemResponse>>($"{ListUrl(householdId, listId)}/items");
        Assert.Equal(["Milk", "Candles"], paged!.Items.Select(i => i.Name));
    }

    [Fact]
    public async Task Move_AsAnotherMember_Succeeds()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        var milk = await AddAsync(household.Id, list.Id, "Milk", "Dairy");
        var (member, _) = await _factory.JoinAsNewMemberAsync(_client, household.Id);

        var response = await MoveAsync(member, household.Id, list.Id, milk.Id, "Frozen", 0);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Move_NegativePosition_ReturnsValidationProblem()
    {
        var (householdId, listId) = await NewListAsync();
        var milk = await AddAsync(householdId, listId, "Milk", "Dairy");

        var response = await MoveAsync(_client, householdId, listId, milk.Id, "Dairy", -1);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, (await ReadDetailAsync(householdId, listId)).Items.Single().Position);
    }

    [Fact]
    public async Task Move_CategoryOfAnotherList_ReturnsNotFound_AndChangesNothing()
    {
        var (householdId, listId) = await NewListAsync();
        var milk = await AddAsync(householdId, listId, "Milk", "Dairy");
        var otherList = await _client.CreateGroceryListAsync(householdId, "Other");
        await AddAsync(householdId, otherList.Id, "Peas", "Frozen");
        var foreignCategory = (await ReadDetailAsync(householdId, otherList.Id)).Categories.Single();

        var unknown = await MoveToCategoryIdAsync(_client, householdId, listId, milk.Id, Guid.NewGuid(), 0);
        var foreign = await MoveToCategoryIdAsync(_client, householdId, listId, milk.Id, foreignCategory.Id, 0);

        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal("Dairy", (await ReadDetailAsync(householdId, listId)).Items.Single().Category);
    }

    [Fact]
    public async Task Move_UnknownList_ReturnsNotFound()
    {
        var household = await _client.CreateHouseholdAsync();

        var response = await MoveAsync(_client, household.Id, Guid.NewGuid(), Guid.NewGuid(), "Dairy", 0);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Move_ListOfAnotherHousehold_ReturnsNotFound()
    {
        var household = await _client.CreateHouseholdAsync();
        var other = await _client.CreateHouseholdAsync();
        var otherList = await _client.CreateGroceryListAsync(other.Id);
        var otherItem = await AddAsync(other.Id, otherList.Id, "Milk", "Dairy");

        var response = await MoveAsync(_client, household.Id, otherList.Id, otherItem.Id, "Frozen", 0);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Move_ItemNotOnTheList_ReturnsNotFound()
    {
        var (householdId, listId) = await NewListAsync();
        var otherList = await _client.CreateGroceryListAsync(householdId, "Other");
        var elsewhere = await AddAsync(householdId, otherList.Id, "Milk", "Dairy");

        var unknown = await MoveAsync(_client, householdId, listId, Guid.NewGuid(), "Dairy", 0);
        var onAnotherList = await MoveAsync(_client, householdId, listId, elsewhere.Id, "Dairy", 0);

        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, onAnotherList.StatusCode);
    }

    [Fact]
    public async Task Move_NonMemberCaller_ReturnsNotFound()
    {
        var (householdId, listId) = await NewListAsync();
        var milk = await AddAsync(householdId, listId, "Milk", "Dairy");

        var response = await MoveAsync(_factory.CreateClientFor(TestUser.Friend), householdId, listId, milk.Id, "Frozen", 0);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Dairy", (await ReadDetailAsync(householdId, listId)).Items.Single().Category);
    }

    private async Task<(Guid HouseholdId, Guid ListId)> NewListAsync()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        return (household.Id, list.Id);
    }

    private async Task<GroceryItemResponse> AddAsync(Guid householdId, Guid listId, string name, string? category)
    {
        var response = await _client.PostAsJsonAsync($"{ListUrl(householdId, listId)}/items", new CreateGroceryItemRequest { Name = name, Category = category });
        return await ApiClientExtensions.ReadCreatedAsync<GroceryItemResponse>(response);
    }

    private async Task<GroceryListDetailResponse> ReadDetailAsync(Guid householdId, Guid listId) =>
        (await _client.GetFromJsonAsync<GroceryListDetailResponse>(ListUrl(householdId, listId)))!;

    private static string ListUrl(Guid householdId, Guid listId) => $"/api/households/{householdId}/grocery-lists/{listId}";

    /// <summary>Moves to the list's category with that name, which the owner adds first if the list does not have it yet.</summary>
    private async Task<HttpResponseMessage> MoveAsync(HttpClient client, Guid householdId, Guid listId, Guid itemId, string? category, int position) =>
        await MoveToCategoryIdAsync(client, householdId, listId, itemId, category is null ? null : await CategoryIdAsync(householdId, listId, category), position);

    private static Task<HttpResponseMessage> MoveToCategoryIdAsync(HttpClient client, Guid householdId, Guid listId, Guid itemId, Guid? categoryId, int position) =>
        client.PutAsJsonAsync(
            $"{ListUrl(householdId, listId)}/items/{itemId}/position",
            new MoveGroceryItemRequest { CategoryId = categoryId, Position = position });

    /// <summary>The id of the list's category with that name, added if missing; a random id when the list cannot be read.</summary>
    private async Task<Guid> CategoryIdAsync(Guid householdId, Guid listId, string name)
    {
        var detail = await _client.GetAsync(ListUrl(householdId, listId));
        if (!detail.IsSuccessStatusCode)
        {
            return Guid.NewGuid();
        }

        var existing = (await detail.Content.ReadFromJsonAsync<GroceryListDetailResponse>())!.Categories.FirstOrDefault(c => c.Name == name);
        if (existing is not null)
        {
            return existing.Id;
        }

        var created = await _client.PostAsJsonAsync($"{ListUrl(householdId, listId)}/categories", new CreateGroceryCategoryRequest { Name = name });
        return (await ApiClientExtensions.ReadCreatedAsync<GroceryCategoryResponse>(created)).Id;
    }
}
