using System.Net;
using System.Net.Http.Json;
using LifePuzzle.Application.Common.Exceptions;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.Pantry;
using LifePuzzle.Infrastructure.Persistence;
using LifePuzzle.IntegrationTests.Auth;
using Microsoft.Extensions.DependencyInjection;

namespace LifePuzzle.IntegrationTests.Pantry;

public class PantryItemsEndpointsTests : IClassFixture<IntegrationTestWebAppFactory>
{
    private readonly IntegrationTestWebAppFactory _factory;
    private readonly HttpClient _client;

    public PantryItemsEndpointsTests(IntegrationTestWebAppFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task CreatePantryItem_ReturnsCreatedWithLocation()
    {
        var household = await _client.CreateHouseholdAsync();

        var response = await _client.PostAsJsonAsync(
            $"/api/households/{household.Id}/pantry-items",
            new CreatePantryItemRequest
            {
                Name = "Rice",
                Quantity = 1.5m,
                Unit = "kg",
                StoragePlace = "Cupboard",
                BestBefore = new DateOnly(2027, 6, 1),
                LowStockThreshold = 0.5m,
            });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var fetched = await _client.GetFromJsonAsync<PantryItemResponse>(response.Headers.Location);
        Assert.Equal((1.5m, "kg", "Cupboard", new DateOnly(2027, 6, 1), false), (fetched!.Quantity, fetched.Unit, fetched.StoragePlace, fetched.BestBefore, fetched.IsLowStock));
    }

    [Theory]
    [InlineData("Garage")]
    [InlineData("fridge")]
    [InlineData("")]
    public async Task CreatePantryItem_WithUnknownStoragePlace_ReturnsBadRequest(string storagePlace)
    {
        var household = await _client.CreateHouseholdAsync();

        var response = await _client.PostAsJsonAsync(
            $"/api/households/{household.Id}/pantry-items",
            new CreatePantryItemRequest { Name = "Rice", Quantity = 1m, StoragePlace = storagePlace });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task UpdatePantryItem_WithUnknownStoragePlace_ReturnsBadRequest()
    {
        var household = await _client.CreateHouseholdAsync();
        var item = await _client.CreatePantryItemAsync(household.Id, "Milk", 1m);

        var response = await _client.PutAsJsonAsync(
            $"/api/households/{household.Id}/pantry-items/{item.Id}",
            new UpdatePantryItemRequest { Name = "Milk", Quantity = 1m, StoragePlace = "Garage" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreatePantryItem_InTheFreezerWithFrozenOn_StoresIt()
    {
        var household = await _client.CreateHouseholdAsync();

        var created = await _client.CreatePantryItemAsync(
            household.Id, "Peas", 1m, storagePlace: "Freezer", frozenOn: new DateOnly(2026, 11, 20));

        var fetched = await _client.GetFromJsonAsync<PantryItemResponse>($"/api/households/{household.Id}/pantry-items/{created.Id}");
        Assert.Equal(("Freezer", new DateOnly(2026, 11, 20)), (fetched!.StoragePlace, fetched.FrozenOn));
    }

    [Theory]
    [InlineData("Fridge")]
    [InlineData("Cupboard")]
    [InlineData(null)]
    public async Task CreatePantryItem_WithFrozenOnOutsideTheFreezer_ReturnsBadRequest(string? storagePlace)
    {
        var household = await _client.CreateHouseholdAsync();

        var response = await _client.PostAsJsonAsync(
            $"/api/households/{household.Id}/pantry-items",
            new CreatePantryItemRequest { Name = "Peas", Quantity = 1m, StoragePlace = storagePlace, FrozenOn = new DateOnly(2026, 11, 20) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task UpdatePantryItem_WithFrozenOnOutsideTheFreezer_ReturnsBadRequest()
    {
        var household = await _client.CreateHouseholdAsync();
        var item = await _client.CreatePantryItemAsync(household.Id, "Peas", 1m, storagePlace: "Freezer", frozenOn: new DateOnly(2026, 11, 20));

        var response = await _client.PutAsJsonAsync(
            $"/api/households/{household.Id}/pantry-items/{item.Id}",
            new UpdatePantryItemRequest { Name = "Peas", Quantity = 1m, StoragePlace = "Fridge", FrozenOn = new DateOnly(2026, 11, 20) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ListPantryItems_ReportsExpiryRelativeToToday()
    {
        var household = await _client.CreateHouseholdAsync();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        await _client.CreatePantryItemAsync(household.Id, "Soon", 1m, bestBefore: today.AddDays(1));
        await _client.CreatePantryItemAsync(household.Id, "Later", 1m, bestBefore: today.AddDays(30));
        await _client.CreatePantryItemAsync(household.Id, "Undated", 1m);

        var all = await _client.GetFromJsonAsync<PagedResponse<PantryItemResponse>>($"/api/households/{household.Id}/pantry-items");

        var byName = all!.Items.ToDictionary(i => i.Name);
        Assert.InRange(byName["Soon"].DaysUntilExpiry!.Value, 0, 1); // 0 when the test straddles UTC midnight
        Assert.True(byName["Soon"].IsExpiringSoon);
        Assert.InRange(byName["Later"].DaysUntilExpiry!.Value, 29, 30);
        Assert.False(byName["Later"].IsExpiringSoon);
        Assert.Null(byName["Undated"].DaysUntilExpiry);
        Assert.False(byName["Undated"].IsExpiringSoon);
    }

    [Fact]
    public async Task ListPantryItems_ExpiringSoonFilter_ReturnsExpiredAndSoonButNotLaterOrUndated()
    {
        var household = await _client.CreateHouseholdAsync();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        await _client.CreatePantryItemAsync(household.Id, "Expired", 1m, bestBefore: today.AddDays(-10));
        await _client.CreatePantryItemAsync(household.Id, "Tomorrow", 1m, bestBefore: today.AddDays(1));
        await _client.CreatePantryItemAsync(household.Id, "Next month", 1m, bestBefore: today.AddDays(30));
        await _client.CreatePantryItemAsync(household.Id, "Undated", 1m);

        var page = await _client.GetFromJsonAsync<PagedResponse<PantryItemResponse>>(
            $"/api/households/{household.Id}/pantry-items?expiringSoon=true");

        Assert.Equal(["Expired", "Tomorrow"], page!.Items.Select(i => i.Name));
        Assert.Equal(2, page.TotalCount);
    }

    [Fact]
    public async Task ListPantryItems_ExpiringSoonFilter_PagesOverTheFilteredSet()
    {
        var household = await _client.CreateHouseholdAsync();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        await _client.CreatePantryItemAsync(household.Id, "A", 1m, bestBefore: today.AddDays(1));
        await _client.CreatePantryItemAsync(household.Id, "B", 1m, bestBefore: today.AddDays(1));
        await _client.CreatePantryItemAsync(household.Id, "C", 1m, bestBefore: today.AddDays(1));
        await _client.CreatePantryItemAsync(household.Id, "Z far away", 1m, bestBefore: today.AddDays(30));

        var page = await _client.GetFromJsonAsync<PagedResponse<PantryItemResponse>>(
            $"/api/households/{household.Id}/pantry-items?expiringSoon=true&page=2&pageSize=2");

        Assert.Equal(3, page!.TotalCount);
        Assert.Equal(["C"], page.Items.Select(i => i.Name));
    }

    [Fact]
    public async Task ListPantryItems_NeedsAttention_ReturnsEachItemOnceExpiringFirstThenLowStockByName()
    {
        var household = await _client.CreateHouseholdAsync();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        await _client.CreatePantryItemAsync(household.Id, "Fine", 10m, lowStockThreshold: 2m, bestBefore: today.AddDays(30));
        await _client.CreatePantryItemAsync(household.Id, "Undated and fine", 10m);
        await _client.CreatePantryItemAsync(household.Id, "Low B", 1m, lowStockThreshold: 2m);
        await _client.CreatePantryItemAsync(household.Id, "Low A", 1m, lowStockThreshold: 2m, bestBefore: today.AddDays(30));
        await _client.CreatePantryItemAsync(household.Id, "Expires later", 5m, bestBefore: today.AddDays(2));
        await _client.CreatePantryItemAsync(household.Id, "Expired and low", 0m, lowStockThreshold: 1m, bestBefore: today.AddDays(-5));

        var page = await _client.GetFromJsonAsync<PagedResponse<PantryItemResponse>>(
            $"/api/households/{household.Id}/pantry-items?needsAttention=true");

        Assert.Equal(["Expired and low", "Expires later", "Low A", "Low B"], page!.Items.Select(i => i.Name));
        Assert.Equal(4, page.TotalCount);
    }

    [Fact]
    public async Task ListPantryItems_StoragePlaceFilter_ReturnsOnlyThatPlace()
    {
        var household = await _client.CreateHouseholdAsync();
        await _client.CreatePantryItemAsync(household.Id, "Milk", 1m, storagePlace: "Fridge");
        await _client.CreatePantryItemAsync(household.Id, "Peas", 1m, storagePlace: "Freezer");
        await _client.CreatePantryItemAsync(household.Id, "Rice", 1m, storagePlace: "Cupboard");
        await _client.CreatePantryItemAsync(household.Id, "Somewhere", 1m);

        var freezer = await _client.GetFromJsonAsync<PagedResponse<PantryItemResponse>>(
            $"/api/households/{household.Id}/pantry-items?storagePlace=Freezer");

        Assert.Equal("Peas", Assert.Single(freezer!.Items).Name);
        Assert.Equal(1, freezer.TotalCount);
    }

    [Fact]
    public async Task ListPantryItems_UnknownStoragePlace_ReturnsBadRequest()
    {
        var household = await _client.CreateHouseholdAsync();

        var response = await _client.GetAsync($"/api/households/{household.Id}/pantry-items?storagePlace=Garage");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ListPantryItems_CombinedFilters_AreAnded()
    {
        var household = await _client.CreateHouseholdAsync();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        await _client.CreatePantryItemAsync(household.Id, "Fridge soon", 1m, bestBefore: today.AddDays(1), storagePlace: "Fridge");
        await _client.CreatePantryItemAsync(household.Id, "Freezer soon", 1m, bestBefore: today.AddDays(1), storagePlace: "Freezer");
        await _client.CreatePantryItemAsync(household.Id, "Fridge later", 1m, bestBefore: today.AddDays(30), storagePlace: "Fridge");
        await _client.CreatePantryItemAsync(household.Id, "Fridge low", 1m, lowStockThreshold: 2m, bestBefore: today.AddDays(1), storagePlace: "Fridge");

        var page = await _client.GetFromJsonAsync<PagedResponse<PantryItemResponse>>(
            $"/api/households/{household.Id}/pantry-items?storagePlace=Fridge&expiringSoon=true&lowStock=true");

        Assert.Equal("Fridge low", Assert.Single(page!.Items).Name);
        Assert.Equal(1, page.TotalCount);
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("0.0005")]
    public async Task CreatePantryItem_WithInvalidQuantity_ReturnsBadRequest(string quantity)
    {
        var household = await _client.CreateHouseholdAsync();

        var response = await _client.PostAsJsonAsync(
            $"/api/households/{household.Id}/pantry-items",
            new CreatePantryItemRequest { Name = "Rice", Quantity = decimal.Parse(quantity, System.Globalization.CultureInfo.InvariantCulture) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ListPantryItems_LowStockFilter_ReturnsOnlyRunningLow()
    {
        var household = await _client.CreateHouseholdAsync();
        await _client.CreatePantryItemAsync(household.Id, "Plenty", 10m, lowStockThreshold: 2m);
        var low = await _client.CreatePantryItemAsync(household.Id, "Almost out", 1m, lowStockThreshold: 2m);
        await _client.CreatePantryItemAsync(household.Id, "No threshold", 0m);

        var all = await _client.GetFromJsonAsync<PagedResponse<PantryItemResponse>>($"/api/households/{household.Id}/pantry-items");
        var lowOnly = await _client.GetFromJsonAsync<PagedResponse<PantryItemResponse>>($"/api/households/{household.Id}/pantry-items?lowStock=true");

        Assert.Equal(["Almost out", "No threshold", "Plenty"], all!.Items.Select(i => i.Name));
        Assert.Equal(low.Id, Assert.Single(lowOnly!.Items).Id);
    }

    [Fact]
    public async Task Adjust_CountsDownAndStopsAtZero()
    {
        var household = await _client.CreateHouseholdAsync();
        var eggs = await _client.CreatePantryItemAsync(household.Id, "Eggs", 6m, lowStockThreshold: 2m);
        var url = $"/api/households/{household.Id}/pantry-items/{eggs.Id}/adjustments";

        var used = await (await _client.PostAsJsonAsync(url, new AdjustPantryItemRequest { Delta = -4m })).Content.ReadFromJsonAsync<PantryItemResponse>();
        var response = await _client.PostAsJsonAsync(url, new AdjustPantryItemRequest { Delta = -10m });

        Assert.Equal((2m, true), (used!.Quantity, used.IsLowStock));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(0m, (await response.Content.ReadFromJsonAsync<PantryItemResponse>())!.Quantity);
    }

    [Fact]
    public async Task Adjust_ByZero_ReturnsBadRequest()
    {
        var household = await _client.CreateHouseholdAsync();
        var eggs = await _client.CreatePantryItemAsync(household.Id, "Eggs", 6m);

        var response = await _client.PostAsJsonAsync(
            $"/api/households/{household.Id}/pantry-items/{eggs.Id}/adjustments",
            new AdjustPantryItemRequest { Delta = 0m });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task UpdatePantryItem_ReplacesFields()
    {
        var household = await _client.CreateHouseholdAsync();
        var item = await _client.CreatePantryItemAsync(household.Id, "Milk", 1m);

        var response = await _client.PutAsJsonAsync(
            $"/api/households/{household.Id}/pantry-items/{item.Id}",
            new UpdatePantryItemRequest { Name = "Oat milk", Quantity = 3m, Unit = "l", StoragePlace = "Fridge" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<PantryItemResponse>();
        Assert.Equal(("Oat milk", 3m, "l", "Fridge"), (body!.Name, body.Quantity, body.Unit, body.StoragePlace));
    }

    [Fact]
    public async Task DeletePantryItem_ReturnsNoContent()
    {
        var household = await _client.CreateHouseholdAsync();
        var item = await _client.CreatePantryItemAsync(household.Id, "Milk", 1m);
        var url = $"/api/households/{household.Id}/pantry-items/{item.Id}";

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task GetPantryItem_FromAnotherHousehold_ReturnsNotFound()
    {
        var household = await _client.CreateHouseholdAsync();
        var other = await _client.CreateHouseholdAsync();
        var item = await _client.CreatePantryItemAsync(household.Id, "Milk", 1m);

        var response = await _client.GetAsync($"/api/households/{other.Id}/pantry-items/{item.Id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task NonMember_GetsNotFound()
    {
        var household = await _client.CreateHouseholdAsync();

        var response = await _factory.CreateClientFor(TestUser.Friend).GetAsync($"/api/households/{household.Id}/pantry-items");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task SaveChanges_ItemChangedMeanwhile_ThrowsPersistenceConflict()
    {
        var household = await _client.CreateHouseholdAsync();
        var item = await _client.CreatePantryItemAsync(household.Id, "Eggs", 6m);
        using var first = _factory.Services.CreateScope();
        using var second = _factory.Services.CreateScope();
        var firstContext = first.ServiceProvider.GetRequiredService<AppDbContext>();
        var secondContext = second.ServiceProvider.GetRequiredService<AppDbContext>();
        var firstCopy = await firstContext.PantryItems.FindAsync(item.Id) ?? throw new InvalidOperationException();
        var secondCopy = await secondContext.PantryItems.FindAsync(item.Id) ?? throw new InvalidOperationException();

        firstCopy.Adjust(-1m);
        await firstContext.SaveChangesAsync();
        secondCopy.Adjust(-1m);

        await Assert.ThrowsAsync<PersistenceConflictException>(() => secondContext.SaveChangesAsync());
    }
}
