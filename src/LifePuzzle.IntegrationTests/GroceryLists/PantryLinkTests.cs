using System.Net;
using System.Net.Http.Json;
using LifePuzzle.Contracts.GroceryLists;
using LifePuzzle.Contracts.Pantry;

namespace LifePuzzle.IntegrationTests.GroceryLists;

public class PantryLinkTests : IClassFixture<IntegrationTestWebAppFactory>
{
    private readonly HttpClient _client;

    public PantryLinkTests(IntegrationTestWebAppFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task ImportLowStock_AddsLinkedItemsOnce()
    {
        var household = await _client.CreateHouseholdAsync();
        var milk = await _client.CreatePantryItemAsync(household.Id, "Milk", 0m, lowStockThreshold: 1m);
        await _client.CreatePantryItemAsync(household.Id, "Rice", 5m, lowStockThreshold: 1m);
        var list = await _client.CreateGroceryListAsync(household.Id);

        var first = await ImportAsync(household.Id, list.Id);
        var second = await ImportAsync(household.Id, list.Id);

        var added = Assert.Single(first.AddedItems);
        Assert.Equal(("Milk", milk.Id, 1m, false), (added.Name, added.PantryItemId, added.PantryQuantity, added.IsChecked));
        Assert.Empty(second.AddedItems);
    }

    [Fact]
    public async Task PutAway_RestocksLinkedTickedItemsAndClearsTicked()
    {
        var household = await _client.CreateHouseholdAsync();
        var milk = await _client.CreatePantryItemAsync(household.Id, "Milk", 0.5m, lowStockThreshold: 1m);
        var list = await _client.CreateGroceryListAsync(household.Id);
        var milkItem = await CreateLinkedItemAsync(household.Id, list.Id, "Milk", milk.Id, 2m);
        var candles = await _client.CreateGroceryItemAsync(household.Id, list.Id, "Candles");
        var bread = await _client.CreateGroceryItemAsync(household.Id, list.Id, "Bread");
        await TickAsync(household.Id, list.Id, milkItem);
        await TickAsync(household.Id, list.Id, candles);

        var response = await _client.PostAsync($"/api/households/{household.Id}/grocery-lists/{list.Id}/put-aways", content: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var putAway = (await response.Content.ReadFromJsonAsync<PutAwayResponse>())!;
        var restocked = Assert.Single(putAway.RestockedPantryItems);
        Assert.Equal((milk.Id, 2.5m, false), (restocked.Id, restocked.Quantity, restocked.IsLowStock));
        Assert.Equal(new[] { milkItem.Id, candles.Id }.Order(), putAway.RemovedGroceryItemIds.Order());
        var detail = await _client.GetFromJsonAsync<GroceryListDetailResponse>($"/api/households/{household.Id}/grocery-lists/{list.Id}");
        Assert.Equal(bread.Id, Assert.Single(detail!.Items).Id);
        var pantry = await _client.GetFromJsonAsync<PantryItemResponse>($"/api/households/{household.Id}/pantry-items/{milk.Id}");
        Assert.Equal(2.5m, pantry!.Quantity);
    }

    [Fact]
    public async Task LinkToAnotherHouseholdsPantryItem_ReturnsBadRequest()
    {
        var household = await _client.CreateHouseholdAsync();
        var other = await _client.CreateHouseholdAsync();
        var foreignMilk = await _client.CreatePantryItemAsync(other.Id, "Milk", 1m);
        var list = await _client.CreateGroceryListAsync(household.Id);

        var response = await _client.PostAsJsonAsync(
            $"/api/households/{household.Id}/grocery-lists/{list.Id}/items",
            new CreateGroceryItemRequest { Name = "Milk", PantryItemId = foreignMilk.Id });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task DeletePantryItem_UnlinksGroceryItems()
    {
        var household = await _client.CreateHouseholdAsync();
        var milk = await _client.CreatePantryItemAsync(household.Id, "Milk", 1m);
        var list = await _client.CreateGroceryListAsync(household.Id);
        var item = await CreateLinkedItemAsync(household.Id, list.Id, "Milk", milk.Id, 1m);

        await _client.DeleteAsync($"/api/households/{household.Id}/pantry-items/{milk.Id}");

        var fetched = await _client.GetFromJsonAsync<GroceryItemResponse>(
            $"/api/households/{household.Id}/grocery-lists/{list.Id}/items/{item.Id}");
        Assert.Null(fetched!.PantryItemId);
        Assert.Null(fetched.PantryQuantity);
    }

    [Fact]
    public async Task DeleteHousehold_WithLinkedItems_ReturnsNoContent()
    {
        var household = await _client.CreateHouseholdAsync();
        var milk = await _client.CreatePantryItemAsync(household.Id, "Milk", 1m);
        var list = await _client.CreateGroceryListAsync(household.Id);
        await CreateLinkedItemAsync(household.Id, list.Id, "Milk", milk.Id, 1m);

        var response = await _client.DeleteAsync($"/api/households/{household.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private async Task<LowStockImportResponse> ImportAsync(Guid householdId, Guid listId)
    {
        var response = await _client.PostAsync($"/api/households/{householdId}/grocery-lists/{listId}/low-stock-imports", content: null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<LowStockImportResponse>())!;
    }

    private async Task<GroceryItemResponse> CreateLinkedItemAsync(Guid householdId, Guid listId, string name, Guid pantryItemId, decimal quantity)
    {
        var response = await _client.PostAsJsonAsync(
            $"/api/households/{householdId}/grocery-lists/{listId}/items",
            new CreateGroceryItemRequest { Name = name, PantryItemId = pantryItemId, PantryQuantity = quantity });
        return await ApiClientExtensions.ReadCreatedAsync<GroceryItemResponse>(response);
    }

    private async Task TickAsync(Guid householdId, Guid listId, GroceryItemResponse item)
    {
        var response = await _client.PutAsJsonAsync(
            $"/api/households/{householdId}/grocery-lists/{listId}/items/{item.Id}",
            new UpdateGroceryItemRequest
            {
                Name = item.Name,
                Quantity = item.Quantity,
                IsChecked = true,
                PantryItemId = item.PantryItemId,
                PantryQuantity = item.PantryQuantity,
            });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
