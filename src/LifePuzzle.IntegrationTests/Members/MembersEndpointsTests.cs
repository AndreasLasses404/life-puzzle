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
    public async Task CreateMember_WithoutKind_IsAdult()
    {
        var household = await _client.CreateHouseholdAsync();

        var member = await _client.CreateMemberAsync(household.Id, "Anna");

        Assert.Equal("Adult", member.Kind);
        var fetched = await _client.GetFromJsonAsync<MemberResponse>($"/api/households/{household.Id}/members/{member.Id}");
        Assert.Equal("Adult", fetched!.Kind);
    }

    [Fact]
    public async Task CreateMember_WithChildKind_IsReturnedByEveryMemberEndpoint()
    {
        var household = await _client.CreateHouseholdAsync();

        var child = await _client.CreateMemberAsync(household.Id, "Kid", "Child");

        Assert.Equal("Child", child.Kind);
        var fetched = await _client.GetFromJsonAsync<MemberResponse>($"/api/households/{household.Id}/members/{child.Id}");
        Assert.Equal("Child", fetched!.Kind);
        var list = await _client.GetFromJsonAsync<PagedResponse<MemberResponse>>($"/api/households/{household.Id}/members");
        Assert.Equal("Child", list!.Items.Single(m => m.Id == child.Id).Kind);
        Assert.Equal("Adult", list.Items.Single(m => m.Role == "Owner").Kind);
    }

    [Theory]
    [InlineData("Teen")]
    [InlineData("child")]
    [InlineData("")]
    public async Task CreateMember_WithInvalidKind_ReturnsBadRequest(string kind)
    {
        var household = await _client.CreateHouseholdAsync();

        var response = await _client.PostAsJsonAsync(
            $"/api/households/{household.Id}/members",
            new CreateMemberRequest { Name = "Anna", Kind = kind });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task UpdateMember_ChangesKindBothWays()
    {
        var household = await _client.CreateHouseholdAsync();
        var member = await _client.CreateMemberAsync(household.Id, "Anna");
        var url = $"/api/households/{household.Id}/members/{member.Id}";

        var toChild = await _client.PutAsJsonAsync(url, new UpdateMemberRequest { Name = "Anna", Kind = "Child" });
        Assert.Equal(HttpStatusCode.OK, toChild.StatusCode);
        Assert.Equal("Child", (await toChild.Content.ReadFromJsonAsync<MemberResponse>())!.Kind);
        Assert.Equal("Child", (await _client.GetFromJsonAsync<MemberResponse>(url))!.Kind);

        var toAdult = await _client.PutAsJsonAsync(url, new UpdateMemberRequest { Name = "Anna", Kind = "Adult" });
        Assert.Equal("Adult", (await toAdult.Content.ReadFromJsonAsync<MemberResponse>())!.Kind);
    }

    [Fact]
    public async Task UpdateMember_WithoutKind_KeepsCurrentKind()
    {
        var household = await _client.CreateHouseholdAsync();
        var child = await _client.CreateMemberAsync(household.Id, "Kid", "Child");
        var url = $"/api/households/{household.Id}/members/{child.Id}";

        var response = await _client.PutAsJsonAsync(url, new UpdateMemberRequest { Name = "Kid B" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<MemberResponse>();
        Assert.Equal("Kid B", body!.Name);
        Assert.Equal("Child", body.Kind);
        Assert.Equal("Child", (await _client.GetFromJsonAsync<MemberResponse>(url))!.Kind);
    }

    [Fact]
    public async Task UpdateMember_WithInvalidKind_ReturnsBadRequestAndChangesNothing()
    {
        var household = await _client.CreateHouseholdAsync();
        var member = await _client.CreateMemberAsync(household.Id, "Anna");
        var url = $"/api/households/{household.Id}/members/{member.Id}";

        var response = await _client.PutAsJsonAsync(url, new UpdateMemberRequest { Name = "Changed", Kind = "Teen" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var fetched = await _client.GetFromJsonAsync<MemberResponse>(url);
        Assert.Equal("Anna", fetched!.Name);
        Assert.Equal("Adult", fetched.Kind);
    }

    [Fact]
    public async Task UpdateMember_OwnerToChild_ReturnsConflictAndLeavesMemberUnchanged()
    {
        var household = await _client.CreateHouseholdAsync();
        var owner = await _client.GetFromJsonAsync<MemberResponse>($"/api/households/{household.Id}/members/{household.MemberId}");
        var url = $"/api/households/{household.Id}/members/{household.MemberId}";

        var response = await _client.PutAsJsonAsync(url, new UpdateMemberRequest { Name = "Renamed owner", Kind = "Child" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Member.IsOwner", await response.ReadErrorCodeAsync());
        var after = await _client.GetFromJsonAsync<MemberResponse>(url);
        Assert.Equal(owner!.Name, after!.Name);
        Assert.Equal("Adult", after.Kind);
    }

    [Fact]
    public async Task UpdateMember_OwnerToAdult_Succeeds()
    {
        var household = await _client.CreateHouseholdAsync();
        var url = $"/api/households/{household.Id}/members/{household.MemberId}";

        var response = await _client.PutAsJsonAsync(url, new UpdateMemberRequest { Name = "Owner", Kind = "Adult" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Adult", (await response.Content.ReadFromJsonAsync<MemberResponse>())!.Kind);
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
