using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LifePuzzle.Contracts.Entries;
using LifePuzzle.Contracts.Months;
using LifePuzzle.Domain.Entries;
using LifePuzzle.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace LifePuzzle.IntegrationTests.Months;

public class MonthStatusTests : IClassFixture<IntegrationTestWebAppFactory>
{
    private readonly IntegrationTestWebAppFactory _factory;
    private readonly HttpClient _client;

    public MonthStatusTests(IntegrationTestWebAppFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task CreateMonth_StartsNew()
    {
        var household = await _client.CreateHouseholdAsync();

        var month = await _client.CreateMonthAsync(household.Id, 2026, 12, 0m);

        Assert.Equal("New", month.Status);
        Assert.Null(month.SettledAtUtc);
        Assert.Null(month.CopiedFromMonthId);
        var detail = await _client.GetMonthDetailAsync(household.Id, month.Id);
        Assert.Equal("New", detail.Status);
        Assert.Null(detail.SettledAtUtc);
        Assert.Null(detail.CopiedFromMonthId);
    }

    [Fact]
    public async Task GetMonths_ListsStatus()
    {
        var household = await _client.CreateHouseholdAsync();
        var month = await _client.CreateMonthAsync(household.Id, 2026, 12, 0m);

        var list = await _client.GetFromJsonAsync<Contracts.Common.PagedResponse<MonthListItemResponse>>($"/api/households/{household.Id}/months");

        Assert.Equal("New", Assert.Single(list!.Items, m => m.Id == month.Id).Status);
    }

    [Theory]
    [InlineData("update-month")]
    [InlineData("create-income")]
    [InlineData("update-income")]
    [InlineData("delete-income")]
    [InlineData("create-expense")]
    [InlineData("update-expense")]
    [InlineData("delete-expense")]
    public async Task SuccessfulEdit_MovesNewMonthToOpenAndOpenStaysOpen(string action)
    {
        var (householdId, monthId, memberId) = await SetupAsync();
        var kind = action.EndsWith("income", StringComparison.Ordinal) ? "incomes" : "expenses";

        // Entries are seeded straight into the database: creating them through the API would already open the month.
        Guid? seeded = action.StartsWith("create", StringComparison.Ordinal) || action == "update-month"
            ? null
            : await SeedEntryInDatabaseAsync(monthId, kind, memberId);
        Assert.Equal("New", (await _client.GetMonthDetailAsync(householdId, monthId)).Status);

        await PerformAsync(action, householdId, monthId, kind, memberId, seeded);
        Assert.Equal("Open", (await _client.GetMonthDetailAsync(householdId, monthId)).Status);

        // The same call on an Open month keeps it Open.
        var again = action.StartsWith("delete", StringComparison.Ordinal)
            ? await SeedEntryInDatabaseAsync(monthId, kind, memberId)
            : seeded;
        await PerformAsync(action, householdId, monthId, kind, memberId, again);
        Assert.Equal("Open", (await _client.GetMonthDetailAsync(householdId, monthId)).Status);
    }

    [Fact]
    public async Task FailedEdit_LeavesNewMonthNew()
    {
        var (householdId, monthId, _) = await SetupAsync();

        var response = await _client.PostAsJsonAsync(
            $"/api/households/{householdId}/months/{monthId}/incomes",
            new CreateMonthEntryRequest { MemberId = Guid.NewGuid(), Description = "x", Amount = 1m });

        Assert.False(response.IsSuccessStatusCode);
        Assert.Equal("New", (await _client.GetMonthDetailAsync(householdId, monthId)).Status);
    }

    [Fact]
    public async Task SetStatus_Settled_SettlesAndStampsTime()
    {
        var (householdId, monthId, _) = await SetupAsync();
        var before = DateTimeOffset.UtcNow.AddMinutes(-1);

        var settled = await _client.SettleMonthAsync(householdId, monthId);

        Assert.Equal("Settled", settled.Status);
        Assert.InRange(settled.SettledAtUtc!.Value, before, DateTimeOffset.UtcNow.AddMinutes(1));
        var detail = await _client.GetMonthDetailAsync(householdId, monthId);
        Assert.Equal(("Settled", settled.SettledAtUtc), (detail.Status, detail.SettledAtUtc));
    }

    [Fact]
    public async Task SetStatus_Open_ReopensAndClearsSettledAt()
    {
        var (householdId, monthId, _) = await SetupAsync();
        await _client.SettleMonthAsync(householdId, monthId);

        var reopened = await _client.ReopenMonthAsync(householdId, monthId);

        Assert.Equal("Open", reopened.Status);
        Assert.Null(reopened.SettledAtUtc);
    }

    [Fact]
    public async Task SetStatus_SameStatusAgain_SucceedsWithoutChangingAnything()
    {
        var (householdId, monthId, _) = await SetupAsync();
        var first = await _client.SettleMonthAsync(householdId, monthId);

        var second = await _client.SettleMonthAsync(householdId, monthId);

        Assert.Equal(Serialize(first), Serialize(second));
    }

    [Fact]
    public async Task SetStatus_OpenOnOpenMonth_SucceedsWithoutChangingAnything()
    {
        var (householdId, monthId, memberId) = await SetupAsync();
        await SeedEntryAsync(householdId, monthId, "incomes", memberId);
        var before = await _client.GetMonthDetailAsync(householdId, monthId);

        var response = await _client.ReopenMonthAsync(householdId, monthId);

        Assert.Equal("Open", response.Status);
        Assert.Equal(before.UpdatedAtUtc, response.UpdatedAtUtc);
    }

    [Theory]
    [InlineData("New")]
    [InlineData("Closed")]
    [InlineData("settled")]
    [InlineData("")]
    public async Task SetStatus_OtherThanOpenOrSettled_ReturnsBadRequest(string status)
    {
        var (householdId, monthId, _) = await SetupAsync();

        var response = await _client.SetMonthStatusAsync(householdId, monthId, status);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("New", (await _client.GetMonthDetailAsync(householdId, monthId)).Status);
    }

    [Fact]
    public async Task SetStatus_WithoutBody_ReturnsBadRequest()
    {
        var (householdId, monthId, _) = await SetupAsync();

        var response = await _client.PutAsJsonAsync($"/api/households/{householdId}/months/{monthId}/status", new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task SetStatus_UnknownMonth_ReturnsNotFound()
    {
        var household = await _client.CreateHouseholdAsync();

        var response = await _client.SetMonthStatusAsync(household.Id, Guid.NewGuid(), "Settled");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task SetStatus_AnyMemberMaySettleAndReopen()
    {
        var (householdId, monthId, _) = await SetupAsync();
        var (member, _) = await _factory.JoinAsNewMemberAsync(_client, householdId);

        var settled = await member.SettleMonthAsync(householdId, monthId);
        var reopened = await member.ReopenMonthAsync(householdId, monthId);

        Assert.Equal("Settled", settled.Status);
        Assert.Equal("Open", reopened.Status);
    }

    [Fact]
    public async Task SettledMonth_RejectsEveryWriteAndChangesNothing()
    {
        var (householdId, monthId, memberId) = await SetupAsync(foodBudget: 500m);
        var income = await SeedEntryAsync(householdId, monthId, "incomes", memberId);
        var expense = await SeedEntryAsync(householdId, monthId, "expenses", memberId);
        await _client.SettleMonthAsync(householdId, monthId);
        var before = Serialize(await _client.GetMonthDetailAsync(householdId, monthId));
        var monthUrl = $"/api/households/{householdId}/months/{monthId}";

        var responses = new[]
        {
            await _client.PutAsJsonAsync(monthUrl, new UpdateMonthRequest { FoodBudget = 1m, ParticipantIds = [memberId] }),
            await _client.DeleteAsync(monthUrl),
            await CreateEntryResponseAsync(householdId, monthId, "incomes", memberId),
            await CreateEntryResponseAsync(householdId, monthId, "expenses", memberId),
            await UpdateEntryResponseAsync(householdId, monthId, "incomes", income.Id, memberId),
            await UpdateEntryResponseAsync(householdId, monthId, "expenses", expense.Id, memberId),
            await _client.DeleteAsync($"{monthUrl}/incomes/{income.Id}"),
            await _client.DeleteAsync($"{monthUrl}/expenses/{expense.Id}"),
        };

        foreach (var response in responses)
        {
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal("Month.Settled", await response.ReadErrorCodeAsync());
        }

        Assert.Equal(before, Serialize(await _client.GetMonthDetailAsync(householdId, monthId)));
    }

    [Fact]
    public async Task ReopenedMonth_AcceptsWritesAgain()
    {
        var (householdId, monthId, memberId) = await SetupAsync();
        var income = await SeedEntryAsync(householdId, monthId, "incomes", memberId);
        await _client.SettleMonthAsync(householdId, monthId);
        await _client.ReopenMonthAsync(householdId, monthId);
        var monthUrl = $"/api/households/{householdId}/months/{monthId}";

        Assert.Equal(HttpStatusCode.OK, (await UpdateEntryResponseAsync(householdId, monthId, "incomes", income.Id, memberId)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await CreateEntryResponseAsync(householdId, monthId, "expenses", memberId)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.PutAsJsonAsync(monthUrl, new UpdateMonthRequest { FoodBudget = 1m, ParticipantIds = [memberId] })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"{monthUrl}/incomes/{income.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync(monthUrl)).StatusCode);
    }

    [Fact]
    public async Task SettledMonth_StillReadable_WithTheSameSettlement()
    {
        var (householdId, monthId, memberId) = await SetupAsync(foodBudget: 400m);
        await SeedEntryAsync(householdId, monthId, "incomes", memberId);
        await SeedEntryAsync(householdId, monthId, "expenses", memberId);
        var beforeDetail = await _client.GetMonthDetailAsync(householdId, monthId);
        var settlementUrl = $"/api/households/{householdId}/months/{monthId}/settlement";
        var beforeSettlement = await _client.GetStringAsync(settlementUrl);

        await _client.SettleMonthAsync(householdId, monthId);

        var afterDetail = await _client.GetMonthDetailAsync(householdId, monthId);
        Assert.Equal(Serialize(beforeDetail.Settlement), Serialize(afterDetail.Settlement));
        Assert.Equal(Serialize(beforeDetail.Incomes), Serialize(afterDetail.Incomes));
        Assert.Equal(beforeSettlement, await _client.GetStringAsync(settlementUrl));
    }

    private async Task PerformAsync(string action, Guid householdId, Guid monthId, string kind, Guid memberId, Guid? seeded)
    {
        var monthUrl = $"/api/households/{householdId}/months/{monthId}";
        var response = action switch
        {
            "update-month" => await _client.PutAsJsonAsync(monthUrl, new UpdateMonthRequest { FoodBudget = 10m, ParticipantIds = [memberId] }),
            "create-income" or "create-expense" => await CreateEntryResponseAsync(householdId, monthId, kind, memberId),
            "update-income" or "update-expense" => await UpdateEntryResponseAsync(householdId, monthId, kind, seeded!.Value, memberId),
            "delete-income" or "delete-expense" => await _client.DeleteAsync($"{monthUrl}/{kind}/{seeded!.Value}"),
            _ => throw new ArgumentOutOfRangeException(nameof(action), action, null),
        };

        Assert.True(response.IsSuccessStatusCode, $"{action} returned {(int)response.StatusCode}");
    }

    private Task<HttpResponseMessage> CreateEntryResponseAsync(Guid householdId, Guid monthId, string kind, Guid memberId) =>
        _client.PostAsJsonAsync(
            $"/api/households/{householdId}/months/{monthId}/{kind}",
            new CreateMonthEntryRequest { MemberId = memberId, Description = "New", Amount = 5m });

    private Task<HttpResponseMessage> UpdateEntryResponseAsync(Guid householdId, Guid monthId, string kind, Guid entryId, Guid memberId) =>
        _client.PutAsJsonAsync(
            $"/api/households/{householdId}/months/{monthId}/{kind}/{entryId}",
            new UpdateMonthEntryRequest { MemberId = memberId, Description = "Changed", Amount = 7m });

    private async Task<Guid> SeedEntryInDatabaseAsync(Guid monthId, string kind, Guid memberId)
    {
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var entry = MonthEntry.Create(monthId, kind == "incomes" ? EntryKind.Income : EntryKind.Expense, memberId, "Seed", 100m);
        dbContext.MonthEntries.Add(entry);
        await dbContext.SaveChangesAsync();
        return entry.Id;
    }

    private async Task<MonthEntryResponse> SeedEntryAsync(Guid householdId, Guid monthId, string kind, Guid memberId) =>
        await _client.CreateEntryAsync(householdId, monthId, kind, memberId, "Seed", 100m);

    private async Task<(Guid HouseholdId, Guid MonthId, Guid MemberId)> SetupAsync(decimal foodBudget = 0m)
    {
        var household = await _client.CreateHouseholdAsync();
        var members = await _client.GetFromJsonAsync<Contracts.Common.PagedResponse<Contracts.Members.MemberResponse>>(
            $"/api/households/{household.Id}/members");
        var month = await _client.CreateMonthAsync(household.Id, 2026, 12, foodBudget);
        return (household.Id, month.Id, members!.Items.Single().Id);
    }

    private static string Serialize<T>(T value) => JsonSerializer.Serialize(value);
}
