using System.Net;
using System.Net.Http.Json;
using LifePuzzle.Contracts.Households;
using LifePuzzle.Contracts.Members;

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

    internal static async Task<T> ReadCreatedAsync<T>(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<T>();
        Assert.NotNull(body);
        return body;
    }
}
