using System.Net;
using System.Net.Http.Json;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.Members;
using LifePuzzle.Contracts.Months;
using LifePuzzle.Contracts.Settlements;

namespace LifePuzzle.IntegrationTests.Months;

public class MonthsEndpointsTests : IClassFixture<IntegrationTestWebAppFactory>
{
    private readonly HttpClient _client;

    public MonthsEndpointsTests(IntegrationTestWebAppFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task CreateMonth_WithoutParticipantIds_IncludesAllMembers()
    {
        var household = await _client.CreateHouseholdAsync();
        var a = await _client.CreateMemberAsync(household.Id, "A");
        var b = await _client.CreateMemberAsync(household.Id, "B");

        var month = await _client.CreateMonthAsync(household.Id, 2026, 12, 8000m);

        Assert.Equal(3, month.ParticipantIds.Count); // the owner + A + B
        Assert.Contains(a.Id, month.ParticipantIds);
        Assert.Contains(b.Id, month.ParticipantIds);
        Assert.Equal(8000m, month.FoodBudget);
    }

    [Fact]
    public async Task CreateMonth_WithoutParticipantIds_LeavesChildrenOut()
    {
        var household = await _client.CreateHouseholdAsync();
        var adult = await _client.CreateMemberAsync(household.Id, "Adult");
        var child = await _client.CreateMemberAsync(household.Id, "Child", "Child");

        var month = await _client.CreateMonthAsync(household.Id, 2026, 12, 8000m);

        Assert.Equal(new[] { household.MemberId, adult.Id }.Order(), month.ParticipantIds.Order());
        Assert.DoesNotContain(child.Id, month.ParticipantIds);
    }

    [Fact]
    public async Task CreateMonth_WithExplicitParticipantIds_CanIncludeChildren()
    {
        var household = await _client.CreateHouseholdAsync();
        var child = await _client.CreateMemberAsync(household.Id, "Child", "Child");

        var month = await _client.CreateMonthAsync(household.Id, 2026, 12, 0m, [household.MemberId, child.Id]);

        Assert.Equal(new[] { household.MemberId, child.Id }.Order(), month.ParticipantIds.Order());
    }

    [Fact]
    public async Task CreateMonth_ChildTurnedAdult_IsIncludedByDefault()
    {
        var household = await _client.CreateHouseholdAsync();
        var kid = await _client.CreateMemberAsync(household.Id, "Kid", "Child");
        await _client.PutAsJsonAsync(
            $"/api/households/{household.Id}/members/{kid.Id}",
            new UpdateMemberRequest { Name = "Kid", Kind = "Adult" });

        var month = await _client.CreateMonthAsync(household.Id, 2026, 12, 0m);

        Assert.Contains(kid.Id, month.ParticipantIds);
    }

    [Fact]
    public async Task CreateMonth_Duplicate_ReturnsConflict()
    {
        var household = await _client.CreateHouseholdAsync();
        await _client.CreateMemberAsync(household.Id, "A");
        await _client.CreateMonthAsync(household.Id, 2026, 12, 0m);

        var response = await PostMonthAsync(household.Id, new CreateMonthRequest { Year = 2026, Month = 12 });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task CreateMonth_DefaultParticipants_IncludeOwner()
    {
        var household = await _client.CreateHouseholdAsync();
        var members = await _client.GetFromJsonAsync<PagedResponse<MemberResponse>>($"/api/households/{household.Id}/members");

        var month = await _client.CreateMonthAsync(household.Id, 2026, 12, 0m);

        Assert.Equal(members!.Items[0].Id, Assert.Single(month.ParticipantIds));
    }

    [Fact]
    public async Task CreateMonth_WithEmptyParticipantIds_ReturnsBadRequest()
    {
        var household = await _client.CreateHouseholdAsync();
        await _client.CreateMemberAsync(household.Id, "A");

        var response = await PostMonthAsync(household.Id, new CreateMonthRequest { Year = 2026, Month = 12, ParticipantIds = [] });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreateMonth_WithDuplicateParticipantIds_ReturnsCreatedWithDistinctIds()
    {
        var household = await _client.CreateHouseholdAsync();
        var a = await _client.CreateMemberAsync(household.Id, "A");

        var month = await _client.CreateMonthAsync(household.Id, 2026, 12, 0m, [a.Id, a.Id]);

        Assert.Equal([a.Id], month.ParticipantIds);
    }

    [Fact]
    public async Task CreateMonth_WithMemberOfAnotherHousehold_ReturnsBadRequest()
    {
        var household = await _client.CreateHouseholdAsync();
        var other = await _client.CreateHouseholdAsync();
        var a = await _client.CreateMemberAsync(household.Id, "A");
        var stranger = await _client.CreateMemberAsync(other.Id, "X");

        var response = await PostMonthAsync(
            household.Id,
            new CreateMonthRequest { Year = 2026, Month = 12, ParticipantIds = [a.Id, stranger.Id] });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreateMonth_WithOutOfRangeMonth_ReturnsBadRequest()
    {
        var household = await _client.CreateHouseholdAsync();
        await _client.CreateMemberAsync(household.Id, "A");

        var response = await PostMonthAsync(household.Id, new CreateMonthRequest { Year = 2026, Month = 13 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("100.005")]
    [InlineData("10000000000000000")]
    public async Task CreateMonth_WithFoodBudgetNotStorableAsMoney_ReturnsBadRequest(string foodBudget)
    {
        var household = await _client.CreateHouseholdAsync();
        await _client.CreateMemberAsync(household.Id, "A");

        var response = await PostMonthAsync(
            household.Id,
            new CreateMonthRequest { Year = 2026, Month = 12, FoodBudget = decimal.Parse(foodBudget, System.Globalization.CultureInfo.InvariantCulture) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GetMonth_UnderAnotherHousehold_ReturnsNotFound()
    {
        var household = await _client.CreateHouseholdAsync();
        var other = await _client.CreateHouseholdAsync();
        await _client.CreateMemberAsync(household.Id, "A");
        var month = await _client.CreateMonthAsync(household.Id, 2026, 12, 0m);

        var response = await _client.GetAsync($"/api/households/{other.Id}/months/{month.Id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task ListMonths_ReturnsNewestFirst()
    {
        var household = await _client.CreateHouseholdAsync();
        await _client.CreateMemberAsync(household.Id, "A");
        await _client.CreateMonthAsync(household.Id, 2026, 11, 0m);
        await _client.CreateMonthAsync(household.Id, 2026, 12, 0m);

        var body = await _client.GetFromJsonAsync<PagedResponse<MonthResponse>>($"/api/households/{household.Id}/months");

        Assert.Equal(2, body!.TotalCount);
        Assert.Equal(12, body.Items[0].Month);
    }

    [Fact]
    public async Task MemberAddedLater_DoesNotChangeExistingMonth()
    {
        var household = await _client.CreateHouseholdAsync();
        var a = await _client.CreateMemberAsync(household.Id, "A");
        var b = await _client.CreateMemberAsync(household.Id, "B");
        var month = await _client.CreateMonthAsync(household.Id, 2026, 12, 900m);
        await _client.CreateMemberAsync(household.Id, "C");

        var detail = await _client.GetFromJsonAsync<MonthDetailResponse>($"/api/households/{household.Id}/months/{month.Id}");

        Assert.Equal(3, detail!.ParticipantIds.Count); // the owner + A + B, not C
        Assert.Contains(a.Id, detail.ParticipantIds);
        Assert.Contains(b.Id, detail.ParticipantIds);
        Assert.Equal(3, detail.Settlement.Members.Count);
        Assert.Equal(300m, detail.Settlement.FoodSharePerMember);
    }

    [Fact]
    public async Task GetSettlement_ReturnsSettlementForMonth()
    {
        var household = await _client.CreateHouseholdAsync();
        await _client.CreateMemberAsync(household.Id, "A");
        await _client.CreateMemberAsync(household.Id, "B");
        var month = await _client.CreateMonthAsync(household.Id, 2026, 12, 1000m);

        var settlement = await _client.GetFromJsonAsync<SettlementResponse>(
            $"/api/households/{household.Id}/months/{month.Id}/settlement");

        Assert.Equal(333.33m, settlement!.FoodSharePerMember); // the owner + A + B
        Assert.Empty(settlement.Transfers);
    }

    [Fact]
    public async Task DeleteMember_WhoParticipatesInMonth_ReturnsConflict()
    {
        var household = await _client.CreateHouseholdAsync();
        var a = await _client.CreateMemberAsync(household.Id, "A");
        await _client.CreateMonthAsync(household.Id, 2026, 12, 0m);

        var response = await _client.DeleteAsync($"/api/households/{household.Id}/members/{a.Id}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task UpdateMonth_ReplacesFoodBudgetAndParticipants()
    {
        var household = await _client.CreateHouseholdAsync();
        var a = await _client.CreateMemberAsync(household.Id, "A");
        await _client.CreateMemberAsync(household.Id, "B");
        var month = await _client.CreateMonthAsync(household.Id, 2026, 12, 8000m);

        var response = await _client.PutAsJsonAsync(
            $"/api/households/{household.Id}/months/{month.Id}",
            new UpdateMonthRequest { FoodBudget = 5000m, ParticipantIds = [a.Id] });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<MonthResponse>();
        Assert.Equal(5000m, body!.FoodBudget);
        Assert.Equal([a.Id], body.ParticipantIds);
        Assert.NotNull(body.UpdatedAtUtc);
    }

    [Fact]
    public async Task DeleteMonth_ReturnsNoContent_ThenNotFound()
    {
        var household = await _client.CreateHouseholdAsync();
        await _client.CreateMemberAsync(household.Id, "A");
        var month = await _client.CreateMonthAsync(household.Id, 2026, 12, 0m);
        var url = $"/api/households/{household.Id}/months/{month.Id}";

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(url)).StatusCode);
    }

    private Task<HttpResponseMessage> PostMonthAsync(Guid householdId, CreateMonthRequest request) =>
        _client.PostAsJsonAsync($"/api/households/{householdId}/months", request);
}
