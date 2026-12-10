using System.Net;
using System.Net.Http.Json;
using LifePuzzle.Contracts.GroceryLists;
using LifePuzzle.IntegrationTests.Auth;

namespace LifePuzzle.IntegrationTests.GroceryLists;

public class GroceryCategoryAndShopperTests : IClassFixture<IntegrationTestWebAppFactory>
{
    private readonly IntegrationTestWebAppFactory _factory;
    private readonly HttpClient _client;

    public GroceryCategoryAndShopperTests(IntegrationTestWebAppFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task CreateItemWithCategory_ReadsBackEverywhere()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        var listUrl = ListUrl(household.Id, list.Id);

        var response = await _client.PostAsJsonAsync($"{listUrl}/items", new CreateGroceryItemRequest { Name = "Milk", Category = "Dairy" });

        var created = await ApiClientExtensions.ReadCreatedAsync<GroceryItemResponse>(response);
        Assert.Equal("Dairy", created.Category);
        var fetched = await _client.GetFromJsonAsync<GroceryItemResponse>($"{listUrl}/items/{created.Id}");
        Assert.Equal("Dairy", fetched!.Category);
        var items = await _client.GetFromJsonAsync<LifePuzzle.Contracts.Common.PagedResponse<GroceryItemResponse>>($"{listUrl}/items");
        Assert.Equal("Dairy", Assert.Single(items!.Items).Category);
        var detail = await _client.GetFromJsonAsync<GroceryListDetailResponse>(listUrl);
        Assert.Equal("Dairy", Assert.Single(detail!.Items).Category);
    }

    [Fact]
    public async Task CreateItemWithoutCategory_HasNullCategory()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);

        var item = await _client.CreateGroceryItemAsync(household.Id, list.Id, "Candles");

        Assert.Null(item.Category);
    }

    [Fact]
    public async Task CreateItemWithFreeTextCategory_IsAccepted()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);

        var response = await _client.PostAsJsonAsync(
            $"{ListUrl(household.Id, list.Id)}/items",
            new CreateGroceryItemRequest { Name = "Milk", Category = "Aisle7" });

        Assert.Equal("Aisle7", (await ApiClientExtensions.ReadCreatedAsync<GroceryItemResponse>(response)).Category);
    }

    [Fact]
    public async Task UpdateItemWithFreeTextCategory_IsAccepted()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        var item = await _client.CreateGroceryItemAsync(household.Id, list.Id, "Milk");

        var response = await _client.PutAsJsonAsync(
            $"{ListUrl(household.Id, list.Id)}/items/{item.Id}",
            new UpdateGroceryItemRequest { Name = "Milk", Category = "Aisle7" });

        Assert.Equal("Aisle7", (await ApiClientExtensions.ReadOkAsync<GroceryItemResponse>(response)).Category);
    }

    [Fact]
    public async Task CreateItemWithCategoryOverTheLimit_ReturnsBadRequest()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);

        var response = await _client.PostAsJsonAsync(
            $"{ListUrl(household.Id, list.Id)}/items",
            new CreateGroceryItemRequest { Name = "Milk", Category = new string('x', 51) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task UpdateItem_SetsCategory_AndOmittingItClearsIt()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        var item = await _client.CreateGroceryItemAsync(household.Id, list.Id, "Milk");
        var itemUrl = $"{ListUrl(household.Id, list.Id)}/items/{item.Id}";

        var withCategory = await ApiClientExtensions.ReadOkAsync<GroceryItemResponse>(
            await _client.PutAsJsonAsync(itemUrl, new UpdateGroceryItemRequest { Name = "Milk", Category = "Frozen" }));
        var without = await ApiClientExtensions.ReadOkAsync<GroceryItemResponse>(
            await _client.PutAsJsonAsync(itemUrl, new UpdateGroceryItemRequest { Name = "Milk" }));

        Assert.Equal("Frozen", withCategory.Category);
        Assert.Null(without.Category);
        Assert.Null((await _client.GetFromJsonAsync<GroceryItemResponse>(itemUrl))!.Category);
    }

    [Fact]
    public async Task ImportLowStock_AddsItemsWithoutCategory()
    {
        var household = await _client.CreateHouseholdAsync();
        await _client.CreatePantryItemAsync(household.Id, "Milk", 0m, lowStockThreshold: 1m);
        var list = await _client.CreateGroceryListAsync(household.Id);

        var response = await _client.PostAsync($"{ListUrl(household.Id, list.Id)}/low-stock-imports", content: null);

        var import = await ApiClientExtensions.ReadOkAsync<LowStockImportResponse>(response);
        Assert.Null(Assert.Single(import.AddedItems).Category);
    }

    [Fact]
    public async Task NewList_HasNoShopper()
    {
        var household = await _client.CreateHouseholdAsync();

        var list = await _client.CreateGroceryListAsync(household.Id);

        Assert.Null(list.ShopperMemberId);
    }

    [Fact]
    public async Task SetShopper_ReturnsUpdatedList_AndShowsInListAndDetail()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);

        var response = await SetShopperAsync(_client, household.Id, list.Id, household.MemberId);

        var updated = await ApiClientExtensions.ReadOkAsync<GroceryListResponse>(response);
        Assert.Equal(household.MemberId, updated.ShopperMemberId);
        Assert.Equal(list.Id, updated.Id);
        var detail = await _client.GetFromJsonAsync<GroceryListDetailResponse>(ListUrl(household.Id, list.Id));
        Assert.Equal(household.MemberId, detail!.ShopperMemberId);
        var paged = await _client.GetFromJsonAsync<LifePuzzle.Contracts.Common.PagedResponse<GroceryListResponse>>(
            $"/api/households/{household.Id}/grocery-lists");
        Assert.Equal(household.MemberId, Assert.Single(paged!.Items).ShopperMemberId);
    }

    [Fact]
    public async Task SetShopper_NullClearsIt()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        await SetShopperAsync(_client, household.Id, list.Id, household.MemberId);

        var response = await SetShopperAsync(_client, household.Id, list.Id, null);

        Assert.Null((await ApiClientExtensions.ReadOkAsync<GroceryListResponse>(response)).ShopperMemberId);
    }

    [Fact]
    public async Task SetShopper_AsNonOwnerMember_Succeeds()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        var (member, memberId) = await _factory.JoinAsNewMemberAsync(_client, household.Id);

        var response = await SetShopperAsync(member, household.Id, list.Id, memberId);

        Assert.Equal(memberId, (await ApiClientExtensions.ReadOkAsync<GroceryListResponse>(response)).ShopperMemberId);
    }

    [Fact]
    public async Task SetShopper_WithMemberOfAnotherHousehold_ReturnsBadRequest()
    {
        var household = await _client.CreateHouseholdAsync();
        var other = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);

        var response = await SetShopperAsync(_client, household.Id, list.Id, other.MemberId);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var detail = await _client.GetFromJsonAsync<GroceryListDetailResponse>(ListUrl(household.Id, list.Id));
        Assert.Null(detail!.ShopperMemberId);
    }

    [Fact]
    public async Task SetShopper_UnknownList_ReturnsNotFound()
    {
        var household = await _client.CreateHouseholdAsync();

        var response = await SetShopperAsync(_client, household.Id, Guid.NewGuid(), household.MemberId);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task SetShopper_ListOfAnotherHousehold_ReturnsNotFound()
    {
        var household = await _client.CreateHouseholdAsync();
        var other = await _client.CreateHouseholdAsync();
        var otherList = await _client.CreateGroceryListAsync(other.Id);

        var response = await SetShopperAsync(_client, household.Id, otherList.Id, household.MemberId);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task SetShopper_NonMemberCaller_ReturnsNotFound()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);

        var response = await SetShopperAsync(_factory.CreateClientFor(TestUser.Friend), household.Id, list.Id, household.MemberId);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task DeleteShopperMember_ReturnsNoContent_AndClearsShopper()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        var (_, memberId) = await _factory.JoinAsNewMemberAsync(_client, household.Id);
        await SetShopperAsync(_client, household.Id, list.Id, memberId);

        var response = await _client.DeleteAsync($"/api/households/{household.Id}/members/{memberId}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var detail = await _client.GetFromJsonAsync<GroceryListDetailResponse>(ListUrl(household.Id, list.Id));
        Assert.Null(detail!.ShopperMemberId);
    }

    [Fact]
    public async Task RenameList_LeavesShopperUnchanged()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        await SetShopperAsync(_client, household.Id, list.Id, household.MemberId);

        var response = await _client.PutAsJsonAsync(ListUrl(household.Id, list.Id), new UpdateGroceryListRequest { Name = "Party" });

        var renamed = await ApiClientExtensions.ReadOkAsync<GroceryListResponse>(response);
        Assert.Equal("Party", renamed.Name);
        Assert.Equal(household.MemberId, renamed.ShopperMemberId);
    }

    [Fact]
    public async Task PutAway_ClearsShopper_WhetherOrNotAnythingIsTicked()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        var item = await _client.CreateGroceryItemAsync(household.Id, list.Id, "Milk");
        var url = ListUrl(household.Id, list.Id);

        await SetShopperAsync(_client, household.Id, list.Id, household.MemberId);
        var nothingTicked = await _client.PostAsync($"{url}/put-aways", content: null);
        Assert.Equal(HttpStatusCode.OK, nothingTicked.StatusCode);
        Assert.Null((await _client.GetFromJsonAsync<GroceryListDetailResponse>(url))!.ShopperMemberId);

        await SetShopperAsync(_client, household.Id, list.Id, household.MemberId);
        await _client.PutAsJsonAsync($"{url}/items/{item.Id}", new UpdateGroceryItemRequest { Name = "Milk", IsChecked = true });
        var ticked = await _client.PostAsync($"{url}/put-aways", content: null);
        Assert.Equal(HttpStatusCode.OK, ticked.StatusCode);
        var detail = await _client.GetFromJsonAsync<GroceryListDetailResponse>(url);
        Assert.Null(detail!.ShopperMemberId);
        Assert.Empty(detail.Items);
    }

    [Fact]
    public async Task Items_StayOldestFirst_RegardlessOfCategory()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        var url = ListUrl(household.Id, list.Id);
        foreach (var (name, category) in new[] { ("Soda", "Drinks"), ("Apples", "Produce"), ("Bread", "Bakery") })
        {
            await _client.PostAsJsonAsync($"{url}/items", new CreateGroceryItemRequest { Name = name, Category = category });
        }

        var detail = await _client.GetFromJsonAsync<GroceryListDetailResponse>(url);
        var items = await _client.GetFromJsonAsync<LifePuzzle.Contracts.Common.PagedResponse<GroceryItemResponse>>($"{url}/items");

        Assert.Equal(["Soda", "Apples", "Bread"], detail!.Items.Select(i => i.Name));
        Assert.Equal(["Soda", "Apples", "Bread"], items!.Items.Select(i => i.Name));
    }

    private static string ListUrl(Guid householdId, Guid listId) => $"/api/households/{householdId}/grocery-lists/{listId}";

    private static Task<HttpResponseMessage> SetShopperAsync(HttpClient client, Guid householdId, Guid listId, Guid? memberId) =>
        client.PutAsJsonAsync(
            $"{ListUrl(householdId, listId)}/shopper",
            new SetGroceryListShopperRequest { MemberId = memberId });
}

public class GroceryShopperAuthenticationTests : IClassFixture<RealAuthWebAppFactory>
{
    private readonly HttpClient _client;

    public GroceryShopperAuthenticationTests(RealAuthWebAppFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task SetShopper_Anonymous_ReturnsUnauthorized()
    {
        var response = await _client.PutAsJsonAsync(
            $"/api/households/{Guid.NewGuid()}/grocery-lists/{Guid.NewGuid()}/shopper",
            new SetGroceryListShopperRequest { MemberId = null });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
