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

    public static async Task<MemberResponse> CreateMemberAsync(this HttpClient client, Guid householdId, string name)
    {
        var response = await client.PostAsJsonAsync(
            $"/api/households/{householdId}/members",
            new CreateMemberRequest { Name = name });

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
        decimal? lowStockThreshold = null)
    {
        var response = await client.PostAsJsonAsync(
            $"/api/households/{householdId}/pantry-items",
            new CreatePantryItemRequest { Name = name, Quantity = quantity, LowStockThreshold = lowStockThreshold });

        return await ReadCreatedAsync<PantryItemResponse>(response);
    }

    internal static async Task<T> ReadCreatedAsync<T>(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<T>();
        Assert.NotNull(body);
        return body;
    }
}
