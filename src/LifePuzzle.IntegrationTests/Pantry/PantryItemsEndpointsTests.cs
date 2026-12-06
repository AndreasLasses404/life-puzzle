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
                Location = "Cupboard",
                BestBefore = new DateOnly(2027, 6, 1),
                LowStockThreshold = 0.5m,
            });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var fetched = await _client.GetFromJsonAsync<PantryItemResponse>(response.Headers.Location);
        Assert.Equal((1.5m, "kg", "Cupboard", new DateOnly(2027, 6, 1), false), (fetched!.Quantity, fetched.Unit, fetched.Location, fetched.BestBefore, fetched.IsLowStock));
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
            new UpdatePantryItemRequest { Name = "Oat milk", Quantity = 3m, Unit = "l", Location = "Fridge" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<PantryItemResponse>();
        Assert.Equal(("Oat milk", 3m, "l", "Fridge"), (body!.Name, body.Quantity, body.Unit, body.Location));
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
