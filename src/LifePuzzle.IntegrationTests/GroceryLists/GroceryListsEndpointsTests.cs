using System.Net;
using System.Net.Http.Json;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.GroceryLists;
using LifePuzzle.IntegrationTests.Auth;

namespace LifePuzzle.IntegrationTests.GroceryLists;

public class GroceryListsEndpointsTests : IClassFixture<IntegrationTestWebAppFactory>
{
    private readonly IntegrationTestWebAppFactory _factory;
    private readonly HttpClient _client;

    public GroceryListsEndpointsTests(IntegrationTestWebAppFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task CreateGroceryList_ReturnsCreatedWithLocation()
    {
        var household = await _client.CreateHouseholdAsync();

        var response = await _client.PostAsJsonAsync(
            $"/api/households/{household.Id}/grocery-lists",
            new CreateGroceryListRequest { Name = "  Weekly  " });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var fetched = await _client.GetFromJsonAsync<GroceryListDetailResponse>(response.Headers.Location);
        Assert.Equal("Weekly", fetched!.Name);
        Assert.Empty(fetched.Items);
    }

    [Fact]
    public async Task CreateGroceryList_WithBlankName_ReturnsBadRequest()
    {
        var household = await _client.CreateHouseholdAsync();

        var response = await _client.PostAsJsonAsync(
            $"/api/households/{household.Id}/grocery-lists",
            new CreateGroceryListRequest { Name = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ListGroceryLists_NewestFirst_OnlyThisHousehold()
    {
        var household = await _client.CreateHouseholdAsync();
        var other = await _client.CreateHouseholdAsync();
        var older = await _client.CreateGroceryListAsync(household.Id, "Older");
        var newer = await _client.CreateGroceryListAsync(household.Id, "Newer");
        await _client.CreateGroceryListAsync(other.Id, "Elsewhere");

        var body = await _client.GetFromJsonAsync<PagedResponse<GroceryListResponse>>(
            $"/api/households/{household.Id}/grocery-lists");

        Assert.Equal([newer.Id, older.Id], body!.Items.Select(l => l.Id));
    }

    [Fact]
    public async Task ListResponses_CarryItemAndTickedCounts()
    {
        var household = await _client.CreateHouseholdAsync();
        var empty = await _client.CreateGroceryListAsync(household.Id, "Empty");
        Assert.Equal((0, 0), (empty.ItemCount, empty.CheckedItemCount));
        var weekly = await _client.CreateGroceryListAsync(household.Id, "Weekly");
        var url = $"/api/households/{household.Id}/grocery-lists/{weekly.Id}";
        foreach (var name in new[] { "Milk", "Bread", "Eggs" })
        {
            var item = await _client.CreateGroceryItemAsync(household.Id, weekly.Id, name);
            if (name != "Eggs")
            {
                await _client.PutAsJsonAsync($"{url}/items/{item.Id}", new UpdateGroceryItemRequest { Name = name, IsChecked = true });
            }
        }

        var other = await _client.CreateHouseholdAsync();
        var foreign = await _client.CreateGroceryListAsync(other.Id, "Foreign");
        await _client.CreateGroceryItemAsync(other.Id, foreign.Id, "Soap");

        var page = await _client.GetFromJsonAsync<PagedResponse<GroceryListResponse>>($"/api/households/{household.Id}/grocery-lists");
        Assert.Equal(
            [("Weekly", 3, 2), ("Empty", 0, 0)],
            page!.Items.Select(l => (l.Name, l.ItemCount, l.CheckedItemCount)));

        var renamed = await ApiClientExtensions.ReadOkAsync<GroceryListResponse>(
            await _client.PutAsJsonAsync(url, new UpdateGroceryListRequest { Name = "Renamed" }));
        Assert.Equal((3, 2), (renamed.ItemCount, renamed.CheckedItemCount));

        var copy = await ApiClientExtensions.ReadCreatedAsync<GroceryListResponse>(await _client.PostAsJsonAsync(
            $"/api/households/{household.Id}/grocery-lists",
            new CreateGroceryListRequest { Name = "Copy", CopyFromListId = weekly.Id }));
        Assert.Equal((3, 0), (copy.ItemCount, copy.CheckedItemCount));
    }

    [Fact]
    public async Task CheckItem_ShowsInListDetail()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        var milk = await _client.CreateGroceryItemAsync(household.Id, list.Id, "Milk", "2 l");
        await _client.CreateGroceryItemAsync(household.Id, list.Id, "Bread");

        var response = await _client.PutAsJsonAsync(
            $"/api/households/{household.Id}/grocery-lists/{list.Id}/items/{milk.Id}",
            new UpdateGroceryItemRequest { Name = "Milk", Quantity = "2 l", IsChecked = true });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var detail = await _client.GetFromJsonAsync<GroceryListDetailResponse>(
            $"/api/households/{household.Id}/grocery-lists/{list.Id}");
        Assert.Equal(["Milk", "Bread"], detail!.Items.Select(i => i.Name));
        Assert.True(detail.Items[0].IsChecked);
        Assert.False(detail.Items[1].IsChecked);
    }

    [Fact]
    public async Task GetItem_UnderAnotherList_ReturnsNotFound()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        var otherList = await _client.CreateGroceryListAsync(household.Id, "Other");
        var item = await _client.CreateGroceryItemAsync(household.Id, list.Id, "Milk");

        var response = await _client.GetAsync($"/api/households/{household.Id}/grocery-lists/{otherList.Id}/items/{item.Id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task DeleteGroceryList_RemovesItsItems()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        var item = await _client.CreateGroceryItemAsync(household.Id, list.Id, "Milk");
        var listUrl = $"/api/households/{household.Id}/grocery-lists/{list.Id}";

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync(listUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(listUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{listUrl}/items/{item.Id}")).StatusCode);
    }

    [Fact]
    public async Task DeleteHousehold_WithGroceryLists_ReturnsNoContent()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        await _client.CreateGroceryItemAsync(household.Id, list.Id, "Milk");

        var response = await _client.DeleteAsync($"/api/households/{household.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task InvitedMember_CanAddItems()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        await _client.InviteAsync(household.Id, TestUser.Wife.Email);
        var wife = _factory.CreateClientFor(TestUser.Wife);
        await wife.AcceptAllInvitationsAsync();

        var item = await wife.CreateGroceryItemAsync(household.Id, list.Id, "Eggs");

        Assert.Equal(list.Id, item.GroceryListId);
    }

    [Fact]
    public async Task NonMember_GetsNotFound()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);

        var response = await _factory.CreateClientFor(TestUser.Friend)
            .GetAsync($"/api/households/{household.Id}/grocery-lists/{list.Id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
