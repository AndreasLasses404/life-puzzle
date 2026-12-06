using System.Net;
using System.Net.Http.Json;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.Households;
using LifePuzzle.Contracts.Members;

namespace LifePuzzle.IntegrationTests.Households;

public class HouseholdsEndpointsTests : IClassFixture<IntegrationTestWebAppFactory>
{
    private readonly HttpClient _client;

    public HouseholdsEndpointsTests(IntegrationTestWebAppFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task CreateHousehold_WithValidRequest_ReturnsCreatedWithLocation()
    {
        var response = await _client.PostAsJsonAsync("/api/households", new CreateHouseholdRequest { Name = "Home" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        var body = await response.Content.ReadFromJsonAsync<HouseholdResponse>();
        Assert.Equal("Home", body!.Name);
        Assert.Null(body.UpdatedAtUtc);
    }

    [Fact]
    public async Task CreateHousehold_ReturnsOwnersMemberId()
    {
        var created = await _client.CreateHouseholdAsync();

        Assert.Equal(await GetOwnerIdAsync(created.Id), created.MemberId);
    }

    [Fact]
    public async Task GetHouseholdAndList_ReturnOwnersMemberId()
    {
        var created = await _client.CreateHouseholdAsync();
        var ownerId = await GetOwnerIdAsync(created.Id);

        var byId = await _client.GetFromJsonAsync<HouseholdResponse>($"/api/households/{created.Id}");
        var list = await _client.GetFromJsonAsync<PagedResponse<HouseholdResponse>>("/api/households?pageSize=100");

        Assert.Equal(ownerId, byId!.MemberId);
        Assert.Equal(ownerId, list!.Items.Single(h => h.Id == created.Id).MemberId);
    }

    [Fact]
    public async Task UpdateHousehold_ReturnsOwnersMemberId()
    {
        var created = await _client.CreateHouseholdAsync();

        var response = await _client.PutAsJsonAsync($"/api/households/{created.Id}", new UpdateHouseholdRequest { Name = "Renamed" });

        var body = await response.Content.ReadFromJsonAsync<HouseholdResponse>();
        Assert.Equal(await GetOwnerIdAsync(created.Id), body!.MemberId);
    }

    [Fact]
    public async Task ListHouseholds_TwoHouseholds_ReturnDifferentMemberIds()
    {
        var first = await _client.CreateHouseholdAsync();
        var second = await _client.CreateHouseholdAsync();

        var list = await _client.GetFromJsonAsync<PagedResponse<HouseholdResponse>>("/api/households?pageSize=100");

        var firstMemberId = list!.Items.Single(h => h.Id == first.Id).MemberId;
        var secondMemberId = list.Items.Single(h => h.Id == second.Id).MemberId;
        Assert.Equal(await GetOwnerIdAsync(first.Id), firstMemberId);
        Assert.Equal(await GetOwnerIdAsync(second.Id), secondMemberId);
        Assert.NotEqual(firstMemberId, secondMemberId);
    }

    [Fact]
    public async Task CreateHousehold_WithEmptyName_ReturnsBadRequest()
    {
        var response = await _client.PostAsJsonAsync("/api/households", new CreateHouseholdRequest { Name = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GetHousehold_ReturnsCreatedHousehold()
    {
        var created = await _client.CreateHouseholdAsync("Lookup");

        var body = await _client.GetFromJsonAsync<HouseholdResponse>($"/api/households/{created.Id}");

        Assert.Equal("Lookup", body!.Name);
    }

    [Fact]
    public async Task GetHousehold_WithUnknownId_ReturnsNotFound()
    {
        var response = await _client.GetAsync($"/api/households/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task UpdateHousehold_ChangesNameAndStampsUpdatedAt()
    {
        var created = await _client.CreateHouseholdAsync();

        var response = await _client.PutAsJsonAsync($"/api/households/{created.Id}", new UpdateHouseholdRequest { Name = "Renamed" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<HouseholdResponse>();
        Assert.Equal("Renamed", body!.Name);
        Assert.NotNull(body.UpdatedAtUtc);
    }

    [Fact]
    public async Task CreateHousehold_WithoutCurrency_DefaultsToSek()
    {
        var created = await _client.CreateHouseholdAsync();

        Assert.Equal("SEK", created.Currency);
    }

    [Fact]
    public async Task CreateHousehold_WithCurrency_StoresItAndReturnsItEverywhere()
    {
        var response = await _client.PostAsJsonAsync("/api/households", new CreateHouseholdRequest { Name = "Home", Currency = "EUR" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<HouseholdResponse>())!;
        Assert.Equal("EUR", created.Currency);
        Assert.Equal("EUR", (await _client.GetFromJsonAsync<HouseholdResponse>($"/api/households/{created.Id}"))!.Currency);
        var list = await _client.GetFromJsonAsync<PagedResponse<HouseholdResponse>>("/api/households?pageSize=100");
        Assert.Equal("EUR", list!.Items.Single(h => h.Id == created.Id).Currency);
    }

    [Theory]
    [InlineData("sek")]
    [InlineData("SE")]
    [InlineData("SEKK")]
    [InlineData("S3K")]
    [InlineData("")]
    public async Task CreateHousehold_WithInvalidCurrency_ReturnsBadRequest(string currency)
    {
        var response = await _client.PostAsJsonAsync("/api/households", new CreateHouseholdRequest { Name = "Home", Currency = currency });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task UpdateHousehold_ChangesCurrency()
    {
        var created = await _client.CreateHouseholdAsync();
        var url = $"/api/households/{created.Id}";

        var response = await _client.PutAsJsonAsync(url, new UpdateHouseholdRequest { Name = created.Name, Currency = "NOK" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("NOK", (await response.Content.ReadFromJsonAsync<HouseholdResponse>())!.Currency);
        Assert.Equal("NOK", (await _client.GetFromJsonAsync<HouseholdResponse>(url))!.Currency);
    }

    [Fact]
    public async Task UpdateHousehold_WithoutCurrency_KeepsCurrent()
    {
        var created = await _client.CreateHouseholdAsync();
        var url = $"/api/households/{created.Id}";
        await _client.PutAsJsonAsync(url, new UpdateHouseholdRequest { Name = created.Name, Currency = "EUR" });

        var response = await _client.PutAsJsonAsync(url, new UpdateHouseholdRequest { Name = "Renamed" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<HouseholdResponse>();
        Assert.Equal("Renamed", body!.Name);
        Assert.Equal("EUR", body.Currency);
        Assert.Equal("EUR", (await _client.GetFromJsonAsync<HouseholdResponse>(url))!.Currency);
    }

    [Theory]
    [InlineData("eur")]
    [InlineData("EU")]
    [InlineData("EURO")]
    [InlineData("€")]
    [InlineData("")]
    public async Task UpdateHousehold_WithInvalidCurrency_ReturnsBadRequestAndChangesNothing(string currency)
    {
        var created = await _client.CreateHouseholdAsync("Original");
        var url = $"/api/households/{created.Id}";

        var response = await _client.PutAsJsonAsync(url, new UpdateHouseholdRequest { Name = "Changed", Currency = currency });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var after = await _client.GetFromJsonAsync<HouseholdResponse>(url);
        Assert.Equal("Original", after!.Name);
        Assert.Equal("SEK", after.Currency);
    }

    [Fact]
    public async Task UpdateHousehold_ChangingCurrency_DoesNotChangeStoredAmounts()
    {
        var created = await _client.CreateHouseholdAsync();
        var month = await _client.CreateMonthAsync(created.Id, 2026, 12, 8000m);
        await _client.CreateEntryAsync(created.Id, month.Id, "incomes", created.MemberId, "Salary", 30000m);
        var before = await _client.GetMonthDetailAsync(created.Id, month.Id);

        await _client.PutAsJsonAsync($"/api/households/{created.Id}", new UpdateHouseholdRequest { Name = created.Name, Currency = "EUR" });

        var after = await _client.GetMonthDetailAsync(created.Id, month.Id);
        Assert.Equal(8000m, after.FoodBudget);
        Assert.Equal(30000m, Assert.Single(after.Incomes).Amount);
        Assert.Equal(System.Text.Json.JsonSerializer.Serialize(before.Settlement), System.Text.Json.JsonSerializer.Serialize(after.Settlement));
    }

    [Fact]
    public async Task ListHouseholds_ContainsCreatedHousehold()
    {
        var created = await _client.CreateHouseholdAsync();

        var body = await _client.GetFromJsonAsync<PagedResponse<HouseholdResponse>>("/api/households?pageSize=100");

        Assert.Contains(body!.Items, h => h.Id == created.Id);
    }

    [Fact]
    public async Task ListHouseholds_WithHugePage_ReturnsEmptyPage()
    {
        var response = await _client.GetAsync($"/api/households?page={int.MaxValue}&pageSize=100");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<PagedResponse<HouseholdResponse>>();
        Assert.Empty(body!.Items);
    }

    [Fact]
    public async Task DeleteHousehold_ReturnsNoContent_ThenNotFound()
    {
        var created = await _client.CreateHouseholdAsync();

        var response = await _client.DeleteAsync($"/api/households/{created.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/households/{created.Id}")).StatusCode);
    }

    [Fact]
    public async Task DeleteHousehold_WithMembersMonthsAndEntries_ReturnsNoContent()
    {
        var household = await _client.CreateHouseholdAsync();
        var member = await _client.CreateMemberAsync(household.Id, "Anna");
        var month = await _client.CreateMonthAsync(household.Id, 2026, 12, 1000m);
        await _client.CreateEntryAsync(household.Id, month.Id, "incomes", member.Id, "Salary", 30000m);
        await _client.CreateEntryAsync(household.Id, month.Id, "expenses", member.Id, "Rent", 10000m);

        var response = await _client.DeleteAsync($"/api/households/{household.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/households/{household.Id}")).StatusCode);
    }

    private async Task<Guid> GetOwnerIdAsync(Guid householdId)
    {
        var members = await _client.GetFromJsonAsync<PagedResponse<MemberResponse>>($"/api/households/{householdId}/members");
        return members!.Items.Single(m => m.Role == "Owner").Id;
    }
}
