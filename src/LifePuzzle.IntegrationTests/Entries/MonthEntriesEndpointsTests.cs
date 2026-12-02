using System.Net;
using System.Net.Http.Json;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.Entries;
using LifePuzzle.Contracts.Members;
using LifePuzzle.Contracts.Months;

namespace LifePuzzle.IntegrationTests.Entries;

public class MonthEntriesEndpointsTests : IClassFixture<IntegrationTestWebAppFactory>
{
    private readonly HttpClient _client;

    public MonthEntriesEndpointsTests(IntegrationTestWebAppFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Theory]
    [InlineData("incomes")]
    [InlineData("expenses")]
    public async Task CreateEntry_ReturnsCreatedWithLocation(string resource)
    {
        var (householdId, monthId, a, _) = await SetupTwoMemberMonthAsync();

        var response = await _client.PostAsJsonAsync(
            $"/api/households/{householdId}/months/{monthId}/{resource}",
            new CreateMonthEntryRequest { MemberId = a.Id, Description = "Item", Amount = 12.5m });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        var fetched = await _client.GetFromJsonAsync<MonthEntryResponse>(response.Headers.Location);
        Assert.Equal(12.5m, fetched!.Amount);
    }

    [Fact]
    public async Task ListIncomes_DoesNotIncludeExpenses()
    {
        var (householdId, monthId, a, _) = await SetupTwoMemberMonthAsync();
        var income = await _client.CreateEntryAsync(householdId, monthId, "incomes", a.Id, "Salary", 100m);
        await _client.CreateEntryAsync(householdId, monthId, "expenses", a.Id, "Rent", 50m);

        var body = await _client.GetFromJsonAsync<PagedResponse<MonthEntryResponse>>(
            $"/api/households/{householdId}/months/{monthId}/incomes");

        Assert.Equal(income.Id, Assert.Single(body!.Items).Id);
    }

    [Fact]
    public async Task GetExpense_ViaIncomesRoute_ReturnsNotFound()
    {
        var (householdId, monthId, a, _) = await SetupTwoMemberMonthAsync();
        var expense = await _client.CreateEntryAsync(householdId, monthId, "expenses", a.Id, "Rent", 50m);

        var response = await _client.GetAsync($"/api/households/{householdId}/months/{monthId}/incomes/{expense.Id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetIncome_UnderAnotherMonth_ReturnsNotFound()
    {
        var (householdId, monthId, a, _) = await SetupTwoMemberMonthAsync();
        var otherMonth = await _client.CreateMonthAsync(householdId, 2026, 11, 0m);
        var income = await _client.CreateEntryAsync(householdId, monthId, "incomes", a.Id, "Salary", 100m);

        var response = await _client.GetAsync($"/api/households/{householdId}/months/{otherMonth.Id}/incomes/{income.Id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task UpdateIncome_ChangesFields()
    {
        var (householdId, monthId, a, b) = await SetupTwoMemberMonthAsync();
        var income = await _client.CreateEntryAsync(householdId, monthId, "incomes", a.Id, "Salary", 100m);

        var response = await _client.PutAsJsonAsync(
            $"/api/households/{householdId}/months/{monthId}/incomes/{income.Id}",
            new UpdateMonthEntryRequest { MemberId = b.Id, Description = "Bonus", Amount = 200m });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<MonthEntryResponse>();
        Assert.Equal(b.Id, body!.MemberId);
        Assert.Equal("Bonus", body.Description);
        Assert.Equal(200m, body.Amount);
    }

    [Fact]
    public async Task UpdateIncome_ToNonParticipant_ReturnsBadRequest()
    {
        var (householdId, monthId, a, _) = await SetupTwoMemberMonthAsync();
        var outsider = await _client.CreateMemberAsync(householdId, "Late joiner");
        var income = await _client.CreateEntryAsync(householdId, monthId, "incomes", a.Id, "Salary", 100m);

        var response = await _client.PutAsJsonAsync(
            $"/api/households/{householdId}/months/{monthId}/incomes/{income.Id}",
            new UpdateMonthEntryRequest { MemberId = outsider.Id, Description = "Salary", Amount = 100m });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task DeleteExpense_ReturnsNoContent()
    {
        var (householdId, monthId, a, _) = await SetupTwoMemberMonthAsync();
        var expense = await _client.CreateEntryAsync(householdId, monthId, "expenses", a.Id, "Rent", 50m);
        var url = $"/api/households/{householdId}/months/{monthId}/expenses/{expense.Id}";

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task CreateIncome_WithZeroAmount_ReturnsBadRequest()
    {
        var (householdId, monthId, a, _) = await SetupTwoMemberMonthAsync();

        var response = await _client.PostAsJsonAsync(
            $"/api/households/{householdId}/months/{monthId}/incomes",
            new CreateMonthEntryRequest { MemberId = a.Id, Description = "Nothing", Amount = 0m });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("0.015")]
    [InlineData("100000000000000000")]
    public async Task CreateIncome_WithAmountNotStorableAsMoney_ReturnsBadRequest(string amount)
    {
        var (householdId, monthId, a, _) = await SetupTwoMemberMonthAsync();

        var response = await _client.PostAsJsonAsync(
            $"/api/households/{householdId}/months/{monthId}/incomes",
            new CreateMonthEntryRequest { MemberId = a.Id, Description = "Odd", Amount = decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task UpdateMonth_RemovingParticipantWithEntries_ReturnsConflict()
    {
        var (householdId, monthId, a, b) = await SetupTwoMemberMonthAsync();
        await _client.CreateEntryAsync(householdId, monthId, "expenses", b.Id, "Rent", 50m);

        var response = await _client.PutAsJsonAsync(
            $"/api/households/{householdId}/months/{monthId}",
            new UpdateMonthRequest { FoodBudget = 0m, ParticipantIds = [a.Id] });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task GetMonth_TwoMembers_ReturnsExpectedSettlement()
    {
        var (householdId, monthId, a, b) = await SetupTwoMemberMonthAsync(foodBudget: 8000m);
        await _client.CreateEntryAsync(householdId, monthId, "incomes", a.Id, "Salary", 30000m);
        await _client.CreateEntryAsync(householdId, monthId, "incomes", b.Id, "Salary", 20000m);

        var detail = await GetMonthAsync(householdId, monthId);

        Assert.Equal(2, detail.Incomes.Count);
        Assert.Empty(detail.Expenses);
        Assert.All(detail.Settlement.Members, m => Assert.Equal(4000m, m.FoodAccountTransfer));
        var transfer = Assert.Single(detail.Settlement.Transfers);
        Assert.Equal((a.Id, b.Id, 5000m), (transfer.FromMemberId, transfer.ToMemberId, transfer.Amount));
        Assert.All(detail.Settlement.Members, m => Assert.Equal(21000m, m.LeftOverAfterTransfers));
    }

    [Fact]
    public async Task GetMonth_ThreeMembers_ReturnsExpectedSettlement()
    {
        var household = await _client.CreateHouseholdAsync();
        var a = await _client.CreateMemberAsync(household.Id, "A");
        var b = await _client.CreateMemberAsync(household.Id, "B");
        var c = await _client.CreateMemberAsync(household.Id, "C");
        var month = await _client.CreateMonthAsync(household.Id, 2026, 12, 0m, [a.Id, b.Id, c.Id]);
        await _client.CreateEntryAsync(household.Id, month.Id, "incomes", a.Id, "Salary", 40000m);
        await _client.CreateEntryAsync(household.Id, month.Id, "expenses", a.Id, "Car", 4000m);
        await _client.CreateEntryAsync(household.Id, month.Id, "incomes", b.Id, "Salary", 25000m);
        await _client.CreateEntryAsync(household.Id, month.Id, "incomes", c.Id, "Salary", 10000m);

        var detail = await GetMonthAsync(household.Id, month.Id);

        var transfers = detail.Settlement.Transfers;
        Assert.Equal(2, transfers.Count);
        Assert.Contains(transfers, t => t.FromMemberId == a.Id && t.ToMemberId == c.Id && t.Amount == 12333.33m);
        Assert.Contains(transfers, t => t.FromMemberId == b.Id && t.ToMemberId == c.Id && t.Amount == 1333.33m);
        Assert.Equal("C", detail.Settlement.Members.Single(m => m.MemberId == c.Id).Name);
    }

    private async Task<MonthDetailResponse> GetMonthAsync(Guid householdId, Guid monthId) =>
        (await _client.GetFromJsonAsync<MonthDetailResponse>($"/api/households/{householdId}/months/{monthId}"))!;

    private async Task<(Guid HouseholdId, Guid MonthId, MemberResponse A, MemberResponse B)> SetupTwoMemberMonthAsync(
        decimal foodBudget = 0m)
    {
        var household = await _client.CreateHouseholdAsync();
        var a = await _client.CreateMemberAsync(household.Id, "A");
        var b = await _client.CreateMemberAsync(household.Id, "B");
        var month = await _client.CreateMonthAsync(household.Id, 2026, 12, foodBudget, [a.Id, b.Id]);
        return (household.Id, month.Id, a, b);
    }
}
