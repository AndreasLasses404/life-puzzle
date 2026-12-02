using System.Net;
using System.Net.Http.Json;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.Households;
using LifePuzzle.Contracts.Members;

namespace LifePuzzle.IntegrationTests.Auth;

public class HouseholdAccessTests : IClassFixture<IntegrationTestWebAppFactory>
{
    private readonly IntegrationTestWebAppFactory _factory;
    private readonly HttpClient _owner;
    private readonly HttpClient _friend;

    public HouseholdAccessTests(IntegrationTestWebAppFactory factory)
    {
        _factory = factory;
        _owner = factory.CreateClient();
        _friend = factory.CreateClientFor(TestUser.Friend);
    }

    [Fact]
    public async Task CreateHousehold_ByUserNotOnAllowlist_ReturnsForbidden()
    {
        var response = await _friend.PostAsJsonAsync("/api/households", new CreateHouseholdRequest { Name = "Mine" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task CreateHousehold_MakesCallerOwnerMember()
    {
        var household = await _owner.CreateHouseholdAsync();

        var members = await _owner.GetFromJsonAsync<PagedResponse<MemberResponse>>($"/api/households/{household.Id}/members");

        Assert.Equal("Owner", household.Role);
        var owner = Assert.Single(members!.Items);
        Assert.Equal("Owner", owner.Role);
        Assert.True(owner.IsLinked);
        Assert.Equal(TestUser.Owner.Name, owner.Name);
    }

    [Fact]
    public async Task ListHouseholds_OnlyReturnsCallersHouseholds()
    {
        var ownersHousehold = await _owner.CreateHouseholdAsync();
        var wifesHousehold = await _factory.CreateClientFor(TestUser.Wife).CreateHouseholdAsync();

        var owners = await _owner.GetFromJsonAsync<PagedResponse<HouseholdResponse>>("/api/households?pageSize=100");
        var friends = await _friend.GetFromJsonAsync<PagedResponse<HouseholdResponse>>("/api/households?pageSize=100");

        Assert.Contains(owners!.Items, h => h.Id == ownersHousehold.Id);
        Assert.DoesNotContain(owners.Items, h => h.Id == wifesHousehold.Id);
        Assert.Empty(friends!.Items);
    }

    [Theory]
    [InlineData("")]
    [InlineData("/members")]
    [InlineData("/months")]
    [InlineData("/months/{monthId}")]
    [InlineData("/months/{monthId}/incomes")]
    [InlineData("/months/{monthId}/expenses")]
    [InlineData("/months/{monthId}/settlement")]
    public async Task NonMember_GetsNotFound_OnEveryRouteGroup(string path)
    {
        var household = await _owner.CreateHouseholdAsync();
        var month = await _owner.CreateMonthAsync(household.Id, 2026, 12, 0m);
        var url = $"/api/households/{household.Id}{path.Replace("{monthId}", month.Id.ToString())}";

        var response = await _friend.GetAsync(url);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task NonMember_CannotRenameOrDeleteHousehold()
    {
        var household = await _owner.CreateHouseholdAsync();

        var rename = await _friend.PutAsJsonAsync($"/api/households/{household.Id}", new UpdateHouseholdRequest { Name = "Taken" });
        var delete = await _friend.DeleteAsync($"/api/households/{household.Id}");

        Assert.Equal(HttpStatusCode.NotFound, rename.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
    }

    [Fact]
    public async Task DeleteOwnerMember_ReturnsConflict()
    {
        var household = await _owner.CreateHouseholdAsync();
        var members = await _owner.GetFromJsonAsync<PagedResponse<MemberResponse>>($"/api/households/{household.Id}/members");

        var response = await _owner.DeleteAsync($"/api/households/{household.Id}/members/{members!.Items[0].Id}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }
}
