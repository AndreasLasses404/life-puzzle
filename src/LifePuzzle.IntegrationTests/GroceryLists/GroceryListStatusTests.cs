using System.Net;
using System.Net.Http.Json;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.GroceryLists;
using LifePuzzle.IntegrationTests.Auth;

namespace LifePuzzle.IntegrationTests.GroceryLists;

public class GroceryListStatusTests : IClassFixture<IntegrationTestWebAppFactory>
{
    private readonly IntegrationTestWebAppFactory _factory;
    private readonly HttpClient _client;

    public GroceryListStatusTests(IntegrationTestWebAppFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task NewList_IsActiveWithNoCompletion()
    {
        var household = await _client.CreateHouseholdAsync();

        var list = await _client.CreateGroceryListAsync(household.Id);

        Assert.Equal("Active", list.Status);
        Assert.Null(list.CompletedAtUtc);
        Assert.Null(list.CompletedByMemberId);
        var detail = await _client.GetFromJsonAsync<GroceryListDetailResponse>(ListUrl(household.Id, list.Id));
        Assert.Equal("Active", detail!.Status);
    }

    [Fact]
    public async Task MarkDone_RecordsTimeAndCallingMember_ClearsShopper_AndShowsEverywhere()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        var (member, memberId) = await _factory.JoinAsNewMemberAsync(_client, household.Id);
        await _client.PutAsJsonAsync(
            $"{ListUrl(household.Id, list.Id)}/shopper",
            new SetGroceryListShopperRequest { MemberId = household.MemberId });
        var before = DateTimeOffset.UtcNow.AddSeconds(-5);

        var done = await ApiClientExtensions.ReadOkAsync<GroceryListResponse>(
            await member.SetGroceryListStatusAsync(household.Id, list.Id, "Done"));

        Assert.Equal("Done", done.Status);
        Assert.Equal(memberId, done.CompletedByMemberId);
        Assert.NotNull(done.CompletedAtUtc);
        Assert.InRange(done.CompletedAtUtc!.Value, before, DateTimeOffset.UtcNow.AddSeconds(5));
        Assert.Null(done.ShopperMemberId);

        var detail = await _client.GetFromJsonAsync<GroceryListDetailResponse>(ListUrl(household.Id, list.Id));
        Assert.Equal("Done", detail!.Status);
        Assert.Equal(done.CompletedAtUtc, detail.CompletedAtUtc);
        Assert.Equal(memberId, detail.CompletedByMemberId);
        Assert.Null(detail.ShopperMemberId);
        var paged = await _client.GetFromJsonAsync<PagedResponse<GroceryListResponse>>($"/api/households/{household.Id}/grocery-lists");
        var listed = Assert.Single(paged!.Items);
        Assert.Equal((list.Id, "Done", done.CompletedAtUtc, memberId), (listed.Id, listed.Status, listed.CompletedAtUtc, listed.CompletedByMemberId));
    }

    [Fact]
    public async Task MarkDone_WhenAlreadyDone_ReturnsListUnchanged()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        var (member, _) = await _factory.JoinAsNewMemberAsync(_client, household.Id);
        var first = await _client.MarkGroceryListDoneAsync(household.Id, list.Id);

        var again = await ApiClientExtensions.ReadOkAsync<GroceryListResponse>(
            await member.SetGroceryListStatusAsync(household.Id, list.Id, "Done"));

        Assert.Equal("Done", again.Status);
        Assert.Equal(first.CompletedAtUtc, again.CompletedAtUtc);
        Assert.Equal(household.MemberId, again.CompletedByMemberId);
    }

    [Fact]
    public async Task Reopen_ClearsCompletion_AndKeepsShopperNull()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        await _client.MarkGroceryListDoneAsync(household.Id, list.Id);

        var reopened = await ApiClientExtensions.ReadOkAsync<GroceryListResponse>(
            await _client.SetGroceryListStatusAsync(household.Id, list.Id, "Active"));

        Assert.Equal("Active", reopened.Status);
        Assert.Null(reopened.CompletedAtUtc);
        Assert.Null(reopened.CompletedByMemberId);
        Assert.Null(reopened.ShopperMemberId);
        var detail = await _client.GetFromJsonAsync<GroceryListDetailResponse>(ListUrl(household.Id, list.Id));
        Assert.Equal("Active", detail!.Status);
        Assert.Null(detail.CompletedAtUtc);
        Assert.Null(detail.CompletedByMemberId);
    }

    [Fact]
    public async Task SetActive_OnActiveList_ReturnsListUnchanged()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);

        var response = await ApiClientExtensions.ReadOkAsync<GroceryListResponse>(
            await _client.SetGroceryListStatusAsync(household.Id, list.Id, "Active"));

        Assert.Equal(list.Id, response.Id);
        Assert.Equal("Active", response.Status);
        Assert.Null(response.CompletedAtUtc);
        Assert.Null(response.CompletedByMemberId);
    }

    [Fact]
    public async Task ReopenedList_AcceptsItemChangesAgain()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        await _client.MarkGroceryListDoneAsync(household.Id, list.Id);
        await _client.SetGroceryListStatusAsync(household.Id, list.Id, "Active");

        var item = await _client.CreateGroceryItemAsync(household.Id, list.Id, "Milk");

        Assert.Equal("Milk", item.Name);
    }

    [Fact]
    public async Task CompletedByMember_Deleted_SetsCompletedByToNullButStaysDone()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        var (member, memberId) = await _factory.JoinAsNewMemberAsync(_client, household.Id);
        await member.MarkGroceryListDoneAsync(household.Id, list.Id);

        var response = await _client.DeleteAsync($"/api/households/{household.Id}/members/{memberId}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var detail = await _client.GetFromJsonAsync<GroceryListDetailResponse>(ListUrl(household.Id, list.Id));
        Assert.Equal("Done", detail!.Status);
        Assert.NotNull(detail.CompletedAtUtc);
        Assert.Null(detail.CompletedByMemberId);
    }

    [Theory]
    [InlineData("")]
    [InlineData("done")]
    [InlineData("Settled")]
    [InlineData("1")]
    public async Task SetStatus_WithInvalidValue_ReturnsBadRequest(string status)
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);

        var response = await _client.SetGroceryListStatusAsync(household.Id, list.Id, status);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var detail = await _client.GetFromJsonAsync<GroceryListDetailResponse>(ListUrl(household.Id, list.Id));
        Assert.Equal("Active", detail!.Status);
    }

    [Fact]
    public async Task SetStatus_WithMissingStatus_ReturnsBadRequest()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);

        var response = await _client.PutAsJsonAsync($"{ListUrl(household.Id, list.Id)}/status", new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task SetStatus_UnknownList_ReturnsNotFound()
    {
        var household = await _client.CreateHouseholdAsync();

        var response = await _client.SetGroceryListStatusAsync(household.Id, Guid.NewGuid(), "Done");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task SetStatus_ListOfAnotherHousehold_ReturnsNotFound()
    {
        var household = await _client.CreateHouseholdAsync();
        var other = await _client.CreateHouseholdAsync();
        var otherList = await _client.CreateGroceryListAsync(other.Id);

        var response = await _client.SetGroceryListStatusAsync(household.Id, otherList.Id, "Done");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var detail = await _client.GetFromJsonAsync<GroceryListDetailResponse>(ListUrl(other.Id, otherList.Id));
        Assert.Equal("Active", detail!.Status);
    }

    [Fact]
    public async Task SetStatus_NonMemberCaller_ReturnsNotFound()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);

        var response = await _factory.CreateClientFor(TestUser.Friend).SetGroceryListStatusAsync(household.Id, list.Id, "Done");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task DoneList_RejectsItemChanges_WithConflict_AndChangesNothing()
    {
        var household = await _client.CreateHouseholdAsync();
        await _client.CreatePantryItemAsync(household.Id, "Eggs", 0m, lowStockThreshold: 1m);
        var list = await _client.CreateGroceryListAsync(household.Id);
        var milk = await _client.CreateGroceryItemAsync(household.Id, list.Id, "Milk");
        var bread = await _client.CreateGroceryItemAsync(household.Id, list.Id, "Bread");
        await _client.PutAsJsonAsync($"{ListUrl(household.Id, list.Id)}/items/{bread.Id}", new UpdateGroceryItemRequest { Name = "Bread", IsChecked = true });
        var done = await _client.MarkGroceryListDoneAsync(household.Id, list.Id);
        var url = ListUrl(household.Id, list.Id);

        var responses = new Dictionary<string, HttpResponseMessage>
        {
            ["create"] = await _client.PostAsJsonAsync($"{url}/items", new CreateGroceryItemRequest { Name = "Eggs" }),
            ["update"] = await _client.PutAsJsonAsync($"{url}/items/{milk.Id}", new UpdateGroceryItemRequest { Name = "Milk", IsChecked = true }),
            ["delete"] = await _client.DeleteAsync($"{url}/items/{milk.Id}"),
            ["import"] = await _client.PostAsync($"{url}/low-stock-imports", content: null),
            ["put-away"] = await _client.PostAsync($"{url}/put-aways", content: null),
            ["shopper"] = await _client.PutAsJsonAsync($"{url}/shopper", new SetGroceryListShopperRequest { MemberId = household.MemberId }),
            ["move"] = await _client.PutAsJsonAsync($"{url}/items/{bread.Id}/position", new MoveGroceryItemRequest { Position = 0 }),
        };

        foreach (var (name, response) in responses)
        {
            Assert.True(response.StatusCode == HttpStatusCode.Conflict, $"{name} returned {response.StatusCode}");
            Assert.Equal("GroceryList.Done", await response.ReadErrorCodeAsync());
        }

        var detail = await _client.GetFromJsonAsync<GroceryListDetailResponse>(url);
        Assert.Equal(["Milk", "Bread"], detail!.Items.Select(i => i.Name));
        Assert.Equal([0, 1], detail.Items.Select(i => i.Position));
        Assert.False(detail.Items.Single(i => i.Name == "Milk").IsChecked);
        Assert.True(detail.Items.Single(i => i.Name == "Bread").IsChecked);
        Assert.Null(detail.ShopperMemberId);
        Assert.Equal("Done", detail.Status);
        Assert.Equal(done.CompletedAtUtc, detail.CompletedAtUtc);
    }

    [Fact]
    public async Task DoneList_AllowsReadsRenameAndDelete()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        var milk = await _client.CreateGroceryItemAsync(household.Id, list.Id, "Milk");
        var done = await _client.MarkGroceryListDoneAsync(household.Id, list.Id);
        var url = ListUrl(household.Id, list.Id);

        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"{url}/items")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"{url}/items/{milk.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"/api/households/{household.Id}/grocery-lists")).StatusCode);

        var renamed = await ApiClientExtensions.ReadOkAsync<GroceryListResponse>(
            await _client.PutAsJsonAsync(url, new UpdateGroceryListRequest { Name = "Party" }));
        Assert.Equal("Party", renamed.Name);
        Assert.Equal("Done", renamed.Status);
        Assert.Equal(done.CompletedAtUtc, renamed.CompletedAtUtc);
        Assert.Equal(done.CompletedByMemberId, renamed.CompletedByMemberId);

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task PutAway_OnActiveList_DoesNotChangeStatus()
    {
        var household = await _client.CreateHouseholdAsync();
        var list = await _client.CreateGroceryListAsync(household.Id);
        var item = await _client.CreateGroceryItemAsync(household.Id, list.Id, "Milk");
        var url = ListUrl(household.Id, list.Id);
        await _client.PutAsJsonAsync($"{url}/items/{item.Id}", new UpdateGroceryItemRequest { Name = "Milk", IsChecked = true });

        var response = await _client.PostAsync($"{url}/put-aways", content: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var detail = await _client.GetFromJsonAsync<GroceryListDetailResponse>(url);
        Assert.Equal("Active", detail!.Status);
        Assert.Null(detail.CompletedAtUtc);
    }

    [Fact]
    public async Task ListGroceryLists_FiltersByStatus_WithMatchingTotalCount()
    {
        var household = await _client.CreateHouseholdAsync();
        var oldDone = await _client.CreateGroceryListAsync(household.Id, "Old done");
        var active = await _client.CreateGroceryListAsync(household.Id, "Active");
        var newDone = await _client.CreateGroceryListAsync(household.Id, "New done");
        await _client.MarkGroceryListDoneAsync(household.Id, oldDone.Id);
        await _client.MarkGroceryListDoneAsync(household.Id, newDone.Id);
        var url = $"/api/households/{household.Id}/grocery-lists";

        var all = await _client.GetFromJsonAsync<PagedResponse<GroceryListResponse>>(url);
        var done = await _client.GetFromJsonAsync<PagedResponse<GroceryListResponse>>($"{url}?status=Done");
        var activeOnly = await _client.GetFromJsonAsync<PagedResponse<GroceryListResponse>>($"{url}?status=Active");
        var donePage = await _client.GetFromJsonAsync<PagedResponse<GroceryListResponse>>($"{url}?status=Done&page=2&pageSize=1");

        Assert.Equal([newDone.Id, active.Id, oldDone.Id], all!.Items.Select(l => l.Id));
        Assert.Equal(3, all.TotalCount);
        Assert.Equal([newDone.Id, oldDone.Id], done!.Items.Select(l => l.Id));
        Assert.Equal(2, done.TotalCount);
        Assert.All(done.Items, l => Assert.Equal("Done", l.Status));
        Assert.Equal(active.Id, Assert.Single(activeOnly!.Items).Id);
        Assert.Equal(1, activeOnly.TotalCount);
        Assert.Equal(oldDone.Id, Assert.Single(donePage!.Items).Id);
        Assert.Equal(2, donePage.TotalCount);
    }

    [Theory]
    [InlineData("Settled")]
    [InlineData("done")]
    [InlineData("1")]
    [InlineData("")]
    public async Task ListGroceryLists_WithUnknownStatus_ReturnsBadRequest(string status)
    {
        var household = await _client.CreateHouseholdAsync();

        var response = await _client.GetAsync($"/api/households/{household.Id}/grocery-lists?status={status}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static string ListUrl(Guid householdId, Guid listId) => $"/api/households/{householdId}/grocery-lists/{listId}";
}

public class GroceryListStatusAuthenticationTests : IClassFixture<RealAuthWebAppFactory>
{
    private readonly HttpClient _client;

    public GroceryListStatusAuthenticationTests(RealAuthWebAppFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task SetStatus_Anonymous_ReturnsUnauthorized()
    {
        var response = await _client.SetGroceryListStatusAsync(Guid.NewGuid(), Guid.NewGuid(), "Done");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
