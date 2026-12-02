using System.Net;
using System.Net.Http.Json;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.Members;

namespace LifePuzzle.IntegrationTests.Members;

public class MembersEndpointsTests : IClassFixture<IntegrationTestWebAppFactory>
{
    private readonly HttpClient _client;

    public MembersEndpointsTests(IntegrationTestWebAppFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Member_CreateGetUpdateListDelete_RoundTrip()
    {
        var household = await _client.CreateHouseholdAsync();
        var member = await _client.CreateMemberAsync(household.Id, "Anna");
        var url = $"/api/households/{household.Id}/members/{member.Id}";

        var fetched = await _client.GetFromJsonAsync<MemberResponse>(url);
        Assert.Equal("Anna", fetched!.Name);
        Assert.Equal(household.Id, fetched.HouseholdId);

        var updated = await _client.PutAsJsonAsync(url, new UpdateMemberRequest { Name = "Anna B" });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.Equal("Anna B", (await updated.Content.ReadFromJsonAsync<MemberResponse>())!.Name);

        var list = await _client.GetFromJsonAsync<PagedResponse<MemberResponse>>($"/api/households/{household.Id}/members");
        Assert.Equal(2, list!.TotalCount); // the owner + Anna

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task GetMember_UnderAnotherHousehold_ReturnsNotFound()
    {
        var first = await _client.CreateHouseholdAsync();
        var second = await _client.CreateHouseholdAsync();
        var member = await _client.CreateMemberAsync(first.Id, "Anna");

        var response = await _client.GetAsync($"/api/households/{second.Id}/members/{member.Id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task CreateMember_ForMissingHousehold_ReturnsNotFound()
    {
        var response = await _client.PostAsJsonAsync(
            $"/api/households/{Guid.NewGuid()}/members",
            new CreateMemberRequest { Name = "Anna" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task ListMembers_ForMissingHousehold_ReturnsNotFound()
    {
        var response = await _client.GetAsync($"/api/households/{Guid.NewGuid()}/members");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
