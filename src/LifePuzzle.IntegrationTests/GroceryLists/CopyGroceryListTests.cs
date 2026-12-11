using System.Net;
using System.Net.Http.Json;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.GroceryLists;
using LifePuzzle.IntegrationTests.Auth;

namespace LifePuzzle.IntegrationTests.GroceryLists;

public class CopyGroceryListTests : IClassFixture<IntegrationTestWebAppFactory>
{
    private readonly HttpClient _client;

    public CopyGroceryListTests(IntegrationTestWebAppFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Copy_CopiesItemsUntickedInSourceOrder_AndLeavesSourceUntouched()
    {
        var household = await _client.CreateHouseholdAsync();
        var pantry = await _client.CreatePantryItemAsync(household.Id, "Milk", 1m);
        var source = await _client.CreateGroceryListAsync(household.Id, "Last week");
        await SetShopperAsync(household.Id, source.Id, household.MemberId);

        var names = new[] { "Milk", "Bread", "Eggs", "Butter", "Apples", "Soap", "Tea", "Rice" };
        foreach (var name in names)
        {
            var response = await _client.PostAsJsonAsync(
                $"{ListUrl(household.Id, source.Id)}/items",
                new CreateGroceryItemRequest
                {
                    Name = name,
                    Quantity = $"{name.Length} pcs",
                    Category = name == "Soap" ? "Household" : null,
                    PantryItemId = name == "Milk" ? pantry.Id : null,
                    PantryQuantity = name == "Milk" ? 2.5m : null,
                });
            var created = await ApiClientExtensions.ReadCreatedAsync<GroceryItemResponse>(response);
            if (name is "Bread" or "Butter" or "Tea")
            {
                await ApiClientExtensions.ReadOkAsync<GroceryItemResponse>(await _client.PutAsJsonAsync(
                    $"{ListUrl(household.Id, source.Id)}/items/{created.Id}",
                    new UpdateGroceryItemRequest { Name = name, Quantity = created.Quantity, IsChecked = true, Category = created.Category }));
            }
        }

        var sourceBefore = await GetDetailAsync(household.Id, source.Id);

        var response2 = await _client.PostAsJsonAsync(
            $"/api/households/{household.Id}/grocery-lists",
            new CreateGroceryListRequest { Name = "This week", CopyFromListId = source.Id });

        Assert.Equal(HttpStatusCode.Created, response2.StatusCode);
        var copy = await response2.Content.ReadFromJsonAsync<GroceryListResponse>();
        Assert.Equal("This week", copy!.Name);
        Assert.NotEqual(source.Id, copy.Id);
        Assert.Null(copy.ShopperMemberId);
        var copyDetail = await _client.GetFromJsonAsync<GroceryListDetailResponse>(response2.Headers.Location);
        Assert.Equal(copy.Id, copyDetail!.Id);
        Assert.Null(copyDetail.ShopperMemberId);

        Assert.Equal(sourceBefore.Items.Select(i => i.Name), copyDetail.Items.Select(i => i.Name));
        // Items are ordered by position within their category; "Soap" is alone in "Household", the rest are uncategorised.
        Assert.Equal(names.Where(n => n != "Soap"), copyDetail.Items.Where(i => i.Category is null).Select(i => i.Name));
        Assert.Equal(sourceBefore.Items.Select(i => i.Position), copyDetail.Items.Select(i => i.Position));
        for (var i = 0; i < names.Length; i++)
        {
            var from = sourceBefore.Items[i];
            var to = copyDetail.Items[i];
            Assert.NotEqual(from.Id, to.Id);
            Assert.Equal(copy.Id, to.GroceryListId);
            Assert.Equal(from.Quantity, to.Quantity);
            Assert.Equal(from.Category, to.Category);
            Assert.Equal(from.PantryItemId, to.PantryItemId);
            Assert.Equal(from.PantryQuantity, to.PantryQuantity);
            Assert.False(to.IsChecked);
        }

        Assert.Equal(3, sourceBefore.Items.Count(i => i.IsChecked));
        Assert.Equal(pantry.Id, copyDetail.Items[0].PantryItemId);
        Assert.Equal(2.5m, copyDetail.Items[0].PantryQuantity);
        Assert.Equal(("Soap", 0), copyDetail.Items.Where(i => i.Category == "Household").Select(i => (i.Name, i.Position)).Single());
        Assert.Equal(sourceBefore.Categories.Select(c => (c.Name, c.Position)), copyDetail.Categories.Select(c => (c.Name, c.Position)));
        Assert.All(copyDetail.Categories, c => Assert.Equal(copy.Id, c.GroceryListId));
        Assert.DoesNotContain(copyDetail.Categories, c => sourceBefore.Categories.Any(s => s.Id == c.Id));

        var sourceAfter = await GetDetailAsync(household.Id, source.Id);
        Assert.Equal(sourceBefore.Items, sourceAfter.Items);
        Assert.Equal(sourceBefore.Categories, sourceAfter.Categories);
        Assert.Equal(household.MemberId, sourceAfter.ShopperMemberId);
        Assert.Equal(sourceBefore.UpdatedAtUtc, sourceAfter.UpdatedAtUtc);
    }

    [Fact]
    public async Task Copy_OrderIsStable_AcrossRepeatedCopies()
    {
        var household = await _client.CreateHouseholdAsync();
        var source = await _client.CreateGroceryListAsync(household.Id, "Source");
        var names = Enumerable.Range(0, 60).Select(i => $"Item {i:D2}").ToArray();
        foreach (var name in names)
        {
            await _client.CreateGroceryItemAsync(household.Id, source.Id, name);
        }

        for (var round = 0; round < 3; round++)
        {
            var copy = await CopyAsync(household.Id, $"Copy {round}", source.Id);
            var detail = await GetDetailAsync(household.Id, copy.Id);
            Assert.Equal(names, detail.Items.Select(i => i.Name));
        }
    }

    [Fact]
    public async Task Copy_OfCopy_KeepsOrder_AndItemsAddedLaterComeLast()
    {
        var household = await _client.CreateHouseholdAsync();
        var source = await _client.CreateGroceryListAsync(household.Id, "Source");
        foreach (var name in new[] { "A", "B", "C" })
        {
            await _client.CreateGroceryItemAsync(household.Id, source.Id, name);
        }

        var copy = await CopyAsync(household.Id, "Copy", source.Id);
        await _client.CreateGroceryItemAsync(household.Id, copy.Id, "D");
        var second = await CopyAsync(household.Id, "Second", copy.Id);

        var detail = await GetDetailAsync(household.Id, second.Id);
        Assert.Equal(["A", "B", "C", "D"], detail.Items.Select(i => i.Name));
    }

    [Fact]
    public async Task Copy_OfEmptySource_ReturnsCreatedEmptyList()
    {
        var household = await _client.CreateHouseholdAsync();
        var source = await _client.CreateGroceryListAsync(household.Id, "Empty");

        var copy = await CopyAsync(household.Id, "Copy", source.Id);

        Assert.Empty((await GetDetailAsync(household.Id, copy.Id)).Items);
    }

    [Fact]
    public async Task Copy_FromOtherHouseholdsList_ReturnsBadRequest_AndCreatesNothing()
    {
        var household = await _client.CreateHouseholdAsync();
        var other = await _client.CreateHouseholdAsync();
        var foreign = await _client.CreateGroceryListAsync(other.Id, "Foreign");
        await _client.CreateGroceryItemAsync(other.Id, foreign.Id, "Milk");

        var response = await _client.PostAsJsonAsync(
            $"/api/households/{household.Id}/grocery-lists",
            new CreateGroceryListRequest { Name = "Copy", CopyFromListId = foreign.Id });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("GroceryList.CopySourceNotFound", await response.ReadErrorCodeAsync());
        await AssertNoListsAsync(household.Id);
        Assert.Single((await GetDetailAsync(other.Id, foreign.Id)).Items);
    }

    [Fact]
    public async Task Copy_FromUnknownList_ReturnsBadRequest_AndCreatesNothing()
    {
        var household = await _client.CreateHouseholdAsync();

        var response = await _client.PostAsJsonAsync(
            $"/api/households/{household.Id}/grocery-lists",
            new CreateGroceryListRequest { Name = "Copy", CopyFromListId = Guid.NewGuid() });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("GroceryList.CopySourceNotFound", await response.ReadErrorCodeAsync());
        await AssertNoListsAsync(household.Id);
    }

    [Fact]
    public async Task Copy_WithBlankName_ReturnsBadRequest()
    {
        var household = await _client.CreateHouseholdAsync();
        var source = await _client.CreateGroceryListAsync(household.Id, "Source");

        var response = await _client.PostAsJsonAsync(
            $"/api/households/{household.Id}/grocery-lists",
            new CreateGroceryListRequest { Name = "", CopyFromListId = source.Id });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private async Task AssertNoListsAsync(Guid householdId)
    {
        var lists = await _client.GetFromJsonAsync<PagedResponse<GroceryListResponse>>($"/api/households/{householdId}/grocery-lists");
        Assert.Empty(lists!.Items);
    }

    private async Task<GroceryListResponse> CopyAsync(Guid householdId, string name, Guid sourceId)
    {
        var response = await _client.PostAsJsonAsync(
            $"/api/households/{householdId}/grocery-lists",
            new CreateGroceryListRequest { Name = name, CopyFromListId = sourceId });
        return await ApiClientExtensions.ReadCreatedAsync<GroceryListResponse>(response);
    }

    private async Task<GroceryListDetailResponse> GetDetailAsync(Guid householdId, Guid listId) =>
        (await _client.GetFromJsonAsync<GroceryListDetailResponse>(ListUrl(householdId, listId)))!;

    private Task<HttpResponseMessage> SetShopperAsync(Guid householdId, Guid listId, Guid memberId) =>
        _client.PutAsJsonAsync($"{ListUrl(householdId, listId)}/shopper", new SetGroceryListShopperRequest { MemberId = memberId });

    private static string ListUrl(Guid householdId, Guid listId) => $"/api/households/{householdId}/grocery-lists/{listId}";
}
