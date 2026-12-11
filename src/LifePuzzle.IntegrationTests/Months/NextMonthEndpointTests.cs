using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.Entries;
using LifePuzzle.Contracts.Members;
using LifePuzzle.Contracts.Months;

namespace LifePuzzle.IntegrationTests.Months;

public class NextMonthEndpointTests : IClassFixture<IntegrationTestWebAppFactory>
{
    private readonly IntegrationTestWebAppFactory _factory;
    private readonly HttpClient _client;

    public NextMonthEndpointTests(IntegrationTestWebAppFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task CreateNext_CopiesBudgetParticipantsAndEntries()
    {
        var household = await _client.CreateHouseholdAsync();
        var a = await _client.CreateMemberAsync(household.Id, "A");
        var b = await _client.CreateMemberAsync(household.Id, "B");
        await _client.CreateMemberAsync(household.Id, "Not taking part");
        var source = await _client.CreateMonthAsync(household.Id, 2026, 11, 8000m, [a.Id, b.Id]);
        await _client.CreateEntryAsync(household.Id, source.Id, "incomes", a.Id, "Salary", 30000m);
        await _client.CreateEntryAsync(household.Id, source.Id, "incomes", b.Id, "Salary", 20000m);
        await _client.CreateEntryAsync(household.Id, source.Id, "expenses", a.Id, "Car", 4000m);
        var sourceBefore = await _client.GetMonthDetailAsync(household.Id, source.Id);

        var response = await _client.CreateNextMonthAsync(household.Id);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<MonthResponse>())!;
        Assert.Equal((2026, 12), (created.Year, created.Month));
        Assert.Equal("New", created.Status);
        Assert.Null(created.SettledAtUtc);
        Assert.Equal(source.Id, created.CopiedFromMonthId);
        Assert.Equal(8000m, created.FoodBudget);
        Assert.Equal(new[] { a.Id, b.Id }.Order(), created.ParticipantIds.Order());
        Assert.EndsWith($"/api/households/{household.Id}/months/{created.Id}", response.Headers.Location!.AbsolutePath);

        var copy = (await _client.GetFromJsonAsync<MonthDetailResponse>(response.Headers.Location))!;
        Assert.Equal(Entries(sourceBefore.Incomes), Entries(copy.Incomes));
        Assert.Equal(Entries(sourceBefore.Expenses), Entries(copy.Expenses));
        Assert.Empty(copy.Incomes.Select(i => i.Id).Intersect(sourceBefore.Incomes.Select(i => i.Id)));
        Assert.Empty(copy.Expenses.Select(e => e.Id).Intersect(sourceBefore.Expenses.Select(e => e.Id)));
        Assert.Equal(Serialize(sourceBefore.Settlement), Serialize(copy.Settlement));

        // The source month and its entries are untouched.
        var sourceAfter = await _client.GetMonthDetailAsync(household.Id, source.Id);
        Assert.Equal(Serialize(sourceBefore), Serialize(sourceAfter));
    }

    [Fact]
    public async Task CreateNext_CopiesChildParticipantsOfTheSourceMonth()
    {
        var household = await _client.CreateHouseholdAsync();
        var child = await _client.CreateMemberAsync(household.Id, "Child", "Child");
        var source = await _client.CreateMonthAsync(household.Id, 2026, 11, 0m, [household.MemberId, child.Id]);

        var response = await _client.CreateNextMonthAsync(household.Id);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<MonthResponse>())!;
        Assert.Equal(source.ParticipantIds.Order(), created.ParticipantIds.Order());
        Assert.Contains(child.Id, created.ParticipantIds);
    }

    [Fact]
    public async Task CreateNext_DecemberRollsOverToJanuary()
    {
        var household = await _client.CreateHouseholdAsync();
        await _client.CreateMonthAsync(household.Id, 2026, 12, 0m);

        var created = await ReadCreatedMonthAsync(household.Id);

        Assert.Equal((2027, 1), (created.Year, created.Month));
    }

    [Fact]
    public async Task CreateNext_UsesTheLatestMonthByYearThenMonth()
    {
        var household = await _client.CreateHouseholdAsync();
        var late = await _client.CreateMonthAsync(household.Id, 2027, 2, 111m);
        await _client.CreateMonthAsync(household.Id, 2026, 12, 222m);
        await _client.CreateMonthAsync(household.Id, 2027, 1, 333m);

        var created = await ReadCreatedMonthAsync(household.Id);

        Assert.Equal((2027, 3), (created.Year, created.Month));
        Assert.Equal(late.Id, created.CopiedFromMonthId);
        Assert.Equal(111m, created.FoodBudget);
    }

    [Fact]
    public async Task CreateNext_RepeatedCalls_KeepRollingForward()
    {
        var household = await _client.CreateHouseholdAsync();
        await _client.CreateMonthAsync(household.Id, 2026, 11, 0m);

        var december = await ReadCreatedMonthAsync(household.Id);
        var january = await ReadCreatedMonthAsync(household.Id);

        Assert.Equal((2026, 12), (december.Year, december.Month));
        Assert.Equal((2027, 1), (january.Year, january.Month));
        Assert.Equal(december.Id, january.CopiedFromMonthId);
    }

    [Theory]
    [InlineData("Settled")]
    [InlineData("Open")]
    [InlineData("New")]
    public async Task CreateNext_CopiesFromTheLatestMonthWhateverItsStatus(string status)
    {
        var household = await _client.CreateHouseholdAsync();
        var members = await _client.GetFromJsonAsync<PagedResponse<MemberResponse>>($"/api/households/{household.Id}/members");
        var owner = members!.Items.Single();
        var source = await _client.CreateMonthAsync(household.Id, 2026, 5, 100m);
        if (status != "New")
        {
            await _client.CreateEntryAsync(household.Id, source.Id, "incomes", owner.Id, "Salary", 1000m);
        }

        if (status == "Settled")
        {
            await _client.SettleMonthAsync(household.Id, source.Id);
        }

        var created = await ReadCreatedMonthAsync(household.Id);

        Assert.Equal("New", created.Status);
        Assert.Equal(source.Id, created.CopiedFromMonthId);
        Assert.Equal(status, (await _client.GetMonthDetailAsync(household.Id, source.Id)).Status);
        var copy = await _client.GetMonthDetailAsync(household.Id, created.Id);
        Assert.Equal(status == "New" ? 0 : 1, copy.Incomes.Count);
    }

    [Fact]
    public async Task CreateNext_WithNoMonths_ReturnsConflict()
    {
        var household = await _client.CreateHouseholdAsync();

        var response = await _client.CreateNextMonthAsync(household.Id);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Month.NoPreviousMonth", await response.ReadErrorCodeAsync());
    }

    [Fact]
    public async Task CreateNext_AfterDecember2100_ReturnsBadRequest()
    {
        var household = await _client.CreateHouseholdAsync();
        await _client.CreateMonthAsync(household.Id, 2100, 12, 0m);

        var response = await _client.CreateNextMonthAsync(household.Id);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var list = await _client.GetFromJsonAsync<PagedResponse<MonthListItemResponse>>($"/api/households/{household.Id}/months");
        Assert.Single(list!.Items);
    }

    [Fact]
    public async Task CreateNext_November2100_CreatesDecember2100()
    {
        var household = await _client.CreateHouseholdAsync();
        await _client.CreateMonthAsync(household.Id, 2100, 11, 0m);

        var created = await ReadCreatedMonthAsync(household.Id);

        Assert.Equal((2100, 12), (created.Year, created.Month));
    }

    [Fact]
    public async Task CreateNext_ByAnyMember_IsAllowed()
    {
        var household = await _client.CreateHouseholdAsync();
        await _client.CreateMonthAsync(household.Id, 2026, 11, 0m);
        var (member, _) = await _factory.JoinAsNewMemberAsync(_client, household.Id);

        var response = await member.CreateNextMonthAsync(household.Id);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task CreateNext_ByNonMember_ReturnsNotFound()
    {
        var household = await _client.CreateHouseholdAsync();
        await _client.CreateMonthAsync(household.Id, 2026, 11, 0m);
        var stranger = _factory.CreateClientFor(Auth.TestUser.Friend);

        var response = await stranger.CreateNextMonthAsync(household.Id);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task CreateNext_ConcurrentCalls_NeverFailWithServerError()
    {
        var household = await _client.CreateHouseholdAsync();
        await _client.CreateMonthAsync(household.Id, 2026, 11, 0m);

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => _client.CreateNextMonthAsync(household.Id)));

        // A request that lost the race for a month gets 409 (not 500); one that started later may still win the month after.
        Assert.All(responses, r => Assert.True(
            r.StatusCode is HttpStatusCode.Created or HttpStatusCode.Conflict,
            $"Unexpected {(int)r.StatusCode}"));
        var created = responses.Count(r => r.StatusCode == HttpStatusCode.Created);
        Assert.True(created >= 1);
        var list = await _client.GetFromJsonAsync<PagedResponse<MonthListItemResponse>>($"/api/households/{household.Id}/months");
        Assert.Equal(1 + created, list!.TotalCount);
    }

    [Fact]
    public async Task DeletingTheSourceMonth_KeepsTheCopyAndClearsItsLink()
    {
        var household = await _client.CreateHouseholdAsync();
        var source = await _client.CreateMonthAsync(household.Id, 2026, 11, 0m);
        var copy = await ReadCreatedMonthAsync(household.Id);

        var delete = await _client.DeleteAsync($"/api/households/{household.Id}/months/{source.Id}");

        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        var remaining = await _client.GetMonthDetailAsync(household.Id, copy.Id);
        Assert.Null(remaining.CopiedFromMonthId);
    }

    [Fact]
    public async Task DeletingAHouseholdWithCopiedMonths_Succeeds()
    {
        var household = await _client.CreateHouseholdAsync();
        await _client.CreateMonthAsync(household.Id, 2026, 11, 0m);
        await ReadCreatedMonthAsync(household.Id);
        await ReadCreatedMonthAsync(household.Id);

        var response = await _client.DeleteAsync($"/api/households/{household.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private async Task<MonthResponse> ReadCreatedMonthAsync(Guid householdId)
    {
        var response = await _client.CreateNextMonthAsync(householdId);
        return await ApiClientExtensions.ReadCreatedAsync<MonthResponse>(response);
    }

    private static List<(Guid MemberId, string Description, decimal Amount)> Entries(IEnumerable<MonthEntryResponse> entries) =>
        entries.Select(e => (e.MemberId, e.Description, e.Amount))
            .OrderBy(e => e.MemberId).ThenBy(e => e.Description).ToList();

    private static string Serialize<T>(T value) => JsonSerializer.Serialize(value);
}
