using System.Net;
using System.Net.Http.Json;
using LifePuzzle.Contracts.Entries;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.GroceryLists;
using LifePuzzle.Contracts.Households;
using LifePuzzle.Contracts.Invitations;
using LifePuzzle.Contracts.Members;
using LifePuzzle.Contracts.Months;
using LifePuzzle.Contracts.Pantry;

namespace LifePuzzle.IntegrationTests;

internal static class ApiClientExtensions
{
    public static async Task<HouseholdResponse> CreateHouseholdAsync(this HttpClient client, string? name = null)
    {
        var response = await client.PostAsJsonAsync(
            "/api/households",
            new CreateHouseholdRequest { Name = name ?? $"Household {Guid.NewGuid():N}" });

        return await ReadCreatedAsync<HouseholdResponse>(response);
    }

    public static async Task<MemberResponse> CreateMemberAsync(this HttpClient client, Guid householdId, string name, string? kind = null)
    {
        var response = await client.PostAsJsonAsync(
            $"/api/households/{householdId}/members",
            new CreateMemberRequest { Name = name, Kind = kind });

        return await ReadCreatedAsync<MemberResponse>(response);
    }

    public static async Task<MonthResponse> CreateMonthAsync(
        this HttpClient client,
        Guid householdId,
        int year,
        int month,
        decimal foodBudget,
        List<Guid>? participantIds = null)
    {
        var response = await client.PostAsJsonAsync(
            $"/api/households/{householdId}/months",
            new CreateMonthRequest { Year = year, Month = month, FoodBudget = foodBudget, ParticipantIds = participantIds });

        return await ReadCreatedAsync<MonthResponse>(response);
    }

    /// <param name="resource">"incomes" or "expenses".</param>
    public static async Task<MonthEntryResponse> CreateEntryAsync(
        this HttpClient client,
        Guid householdId,
        Guid monthId,
        string resource,
        Guid memberId,
        string description,
        decimal amount)
    {
        var response = await client.PostAsJsonAsync(
            $"/api/households/{householdId}/months/{monthId}/{resource}",
            new CreateMonthEntryRequest { MemberId = memberId, Description = description, Amount = amount });

        return await ReadCreatedAsync<MonthEntryResponse>(response);
    }

    public static async Task<InvitationResponse> InviteAsync(this HttpClient client, Guid householdId, string email, Guid? memberId = null)
    {
        var response = await client.PostAsJsonAsync(
            $"/api/households/{householdId}/invitations",
            new CreateInvitationRequest { Email = email, MemberId = memberId });

        return await ReadCreatedAsync<InvitationResponse>(response);
    }

    /// <summary>What the frontend does right after sign-in: accept every pending invitation.</summary>
    public static async Task<IReadOnlyList<HouseholdResponse>> AcceptAllInvitationsAsync(this HttpClient client)
    {
        var pending = await client.GetFromJsonAsync<PagedResponse<MyInvitationResponse>>("/api/me/invitations?pageSize=100");
        var joined = new List<HouseholdResponse>();
        foreach (var invitation in pending!.Items)
        {
            var response = await client.PostAsync($"/api/me/invitations/{invitation.Id}/acceptance", content: null);
            joined.Add(await ReadCreatedAsync<HouseholdResponse>(response));
        }

        return joined;
    }

    public static async Task<GroceryListResponse> CreateGroceryListAsync(this HttpClient client, Guid householdId, string name = "Weekly")
    {
        var response = await client.PostAsJsonAsync(
            $"/api/households/{householdId}/grocery-lists",
            new CreateGroceryListRequest { Name = name });

        return await ReadCreatedAsync<GroceryListResponse>(response);
    }

    public static Task<HttpResponseMessage> SetGroceryListStatusAsync(this HttpClient client, Guid householdId, Guid groceryListId, string status) =>
        client.PutAsJsonAsync(
            $"/api/households/{householdId}/grocery-lists/{groceryListId}/status",
            new SetGroceryListStatusRequest { Status = status });

    public static async Task<GroceryListResponse> MarkGroceryListDoneAsync(this HttpClient client, Guid householdId, Guid groceryListId) =>
        await ReadOkAsync<GroceryListResponse>(await client.SetGroceryListStatusAsync(householdId, groceryListId, "Done"));

    public static async Task<GroceryItemResponse> CreateGroceryItemAsync(
        this HttpClient client,
        Guid householdId,
        Guid groceryListId,
        string name,
        string? quantity = null)
    {
        var response = await client.PostAsJsonAsync(
            $"/api/households/{householdId}/grocery-lists/{groceryListId}/items",
            new CreateGroceryItemRequest { Name = name, Quantity = quantity });

        return await ReadCreatedAsync<GroceryItemResponse>(response);
    }

    public static async Task<PantryItemResponse> CreatePantryItemAsync(
        this HttpClient client,
        Guid householdId,
        string name,
        decimal quantity,
        decimal? lowStockThreshold = null,
        DateOnly? bestBefore = null,
        string? storagePlace = null,
        DateOnly? frozenOn = null)
    {
        var response = await client.PostAsJsonAsync(
            $"/api/households/{householdId}/pantry-items",
            new CreatePantryItemRequest
            {
                Name = name,
                Quantity = quantity,
                LowStockThreshold = lowStockThreshold,
                BestBefore = bestBefore,
                StoragePlace = storagePlace,
                FrozenOn = frozenOn,
            });

        return await ReadCreatedAsync<PantryItemResponse>(response);
    }

    public static Task<HttpResponseMessage> SetMonthStatusAsync(this HttpClient client, Guid householdId, Guid monthId, string status) =>
        client.PutAsJsonAsync(
            $"/api/households/{householdId}/months/{monthId}/status",
            new SetMonthStatusRequest { Status = status });

    public static async Task<MonthResponse> SettleMonthAsync(this HttpClient client, Guid householdId, Guid monthId) =>
        await ReadOkAsync<MonthResponse>(await client.SetMonthStatusAsync(householdId, monthId, "Settled"));

    public static async Task<MonthResponse> ReopenMonthAsync(this HttpClient client, Guid householdId, Guid monthId) =>
        await ReadOkAsync<MonthResponse>(await client.SetMonthStatusAsync(householdId, monthId, "Open"));

    public static Task<HttpResponseMessage> CreateNextMonthAsync(this HttpClient client, Guid householdId) =>
        client.PostAsync($"/api/households/{householdId}/months/next", content: null);

    public static async Task<MonthDetailResponse> GetMonthDetailAsync(this HttpClient client, Guid householdId, Guid monthId) =>
        (await client.GetFromJsonAsync<MonthDetailResponse>($"/api/households/{householdId}/months/{monthId}"))!;

    /// <summary>The <c>errorCode</c> extension of a Problem Details response, e.g. "Month.Settled".</summary>
    public static async Task<string?> ReadErrorCodeAsync(this HttpResponseMessage response)
    {
        var problem = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        return problem.TryGetProperty("errorCode", out var code) ? code.GetString() : null;
    }

    /// <summary>Invites a new signed-in user to the household and accepts as them; returns their client and member id.</summary>
    public static async Task<(HttpClient Client, Guid MemberId)> JoinAsNewMemberAsync(
        this IntegrationTestWebAppFactory factory,
        HttpClient owner,
        Guid householdId)
    {
        var user = new Auth.TestUser($"uid-{Guid.NewGuid():N}", $"member-{Guid.NewGuid():N}@example.com", "Joiner");
        await owner.InviteAsync(householdId, user.Email);
        var client = factory.CreateClientFor(user);
        var joined = Assert.Single(await client.AcceptAllInvitationsAsync());
        return (client, joined.MemberId);
    }

    internal static async Task<T> ReadOkAsync<T>(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<T>();
        Assert.NotNull(body);
        return body;
    }

    internal static async Task<T> ReadCreatedAsync<T>(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<T>();
        Assert.NotNull(body);
        return body;
    }
}
