using System.Net;
using System.Net.Http.Json;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.Entries;
using LifePuzzle.Contracts.Households;
using LifePuzzle.Contracts.Members;

namespace LifePuzzle.IntegrationTests.Entries;

/// <summary>
/// Members write only their own incomes and expenses; the owner can also write those of unlinked members.
/// Setup: the owner (linked), a linked non-owner member ("friend"), and an unlinked member ("child"), all in one month.
/// </summary>
public class MonthEntryOwnershipTests : IClassFixture<IntegrationTestWebAppFactory>
{
    private readonly IntegrationTestWebAppFactory _factory;
    private readonly HttpClient _owner;

    public MonthEntryOwnershipTests(IntegrationTestWebAppFactory factory)
    {
        _factory = factory;
        _owner = factory.CreateClient();
    }

    [Theory]
    [InlineData("incomes")]
    [InlineData("expenses")]
    public async Task Member_CanCreateUpdateAndDeleteOwnEntries(string resource)
    {
        var s = await SetupAsync();

        var created = await s.Friend.CreateEntryAsync(s.HouseholdId, s.MonthId, resource, s.FriendId, "Mine", 10m);
        var url = $"{s.EntriesUrl(resource)}/{created.Id}";
        var update = await s.Friend.PutAsJsonAsync(url, new UpdateMonthEntryRequest { MemberId = s.FriendId, Description = "Mine v2", Amount = 20m });
        var delete = await s.Friend.DeleteAsync(url);

        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
    }

    [Theory]
    [InlineData("incomes", true)]
    [InlineData("expenses", true)]
    [InlineData("incomes", false)]
    [InlineData("expenses", false)]
    public async Task Member_CannotCreateEntryForAnotherMember(string resource, bool targetIsLinked)
    {
        var s = await SetupAsync();
        var target = targetIsLinked ? s.OwnerId : s.ChildId;

        var response = await s.Friend.PostAsJsonAsync(
            s.EntriesUrl(resource),
            new CreateMonthEntryRequest { MemberId = target, Description = "Not mine", Amount = 5m });

        await AssertNotYourEntryAsync(response);
        Assert.Empty(await ListAsync(s, resource));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Member_CannotUpdateOrDeleteAnotherMembersEntry(bool targetIsLinked)
    {
        var s = await SetupAsync();
        var target = targetIsLinked ? s.OwnerId : s.ChildId;
        var theirs = await _owner.CreateEntryAsync(s.HouseholdId, s.MonthId, "incomes", target, "Theirs", 100m);
        var url = $"{s.EntriesUrl("incomes")}/{theirs.Id}";

        var update = await s.Friend.PutAsJsonAsync(url, new UpdateMonthEntryRequest { MemberId = target, Description = "Hijacked", Amount = 1m });
        var delete = await s.Friend.DeleteAsync(url);

        await AssertNotYourEntryAsync(update);
        await AssertNotYourEntryAsync(delete);
        var unchanged = Assert.Single(await ListAsync(s, "incomes"));
        Assert.Equal(("Theirs", 100m), (unchanged.Description, unchanged.Amount));
    }

    [Fact]
    public async Task Member_CannotMoveOwnEntryToAnotherMember()
    {
        var s = await SetupAsync();
        var mine = await s.Friend.CreateEntryAsync(s.HouseholdId, s.MonthId, "expenses", s.FriendId, "Mine", 10m);

        var response = await s.Friend.PutAsJsonAsync(
            $"{s.EntriesUrl("expenses")}/{mine.Id}",
            new UpdateMonthEntryRequest { MemberId = s.ChildId, Description = "Mine", Amount = 10m });

        await AssertNotYourEntryAsync(response);
        Assert.Equal(s.FriendId, Assert.Single(await ListAsync(s, "expenses")).MemberId);
    }

    [Fact]
    public async Task Member_CannotMoveAnotherMembersEntryToThemselves()
    {
        var s = await SetupAsync();
        var theirs = await _owner.CreateEntryAsync(s.HouseholdId, s.MonthId, "expenses", s.ChildId, "Toys", 10m);

        var response = await s.Friend.PutAsJsonAsync(
            $"{s.EntriesUrl("expenses")}/{theirs.Id}",
            new UpdateMonthEntryRequest { MemberId = s.FriendId, Description = "Toys", Amount = 10m });

        await AssertNotYourEntryAsync(response);
        Assert.Equal(s.ChildId, Assert.Single(await ListAsync(s, "expenses")).MemberId);
    }

    [Theory]
    [InlineData("incomes")]
    [InlineData("expenses")]
    public async Task Owner_CanCreateUpdateAndDeleteEntriesOfUnlinkedMember(string resource)
    {
        var s = await SetupAsync();

        var created = await _owner.CreateEntryAsync(s.HouseholdId, s.MonthId, resource, s.ChildId, "Pocket money", 10m);
        var url = $"{s.EntriesUrl(resource)}/{created.Id}";
        var update = await _owner.PutAsJsonAsync(url, new UpdateMonthEntryRequest { MemberId = s.ChildId, Description = "Pocket money v2", Amount = 20m });
        var delete = await _owner.DeleteAsync(url);

        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
    }

    [Theory]
    [InlineData("incomes")]
    [InlineData("expenses")]
    public async Task Owner_CanWriteOwnEntries(string resource)
    {
        var s = await SetupAsync();

        await _owner.CreateEntryAsync(s.HouseholdId, s.MonthId, resource, s.OwnerId, "Mine", 10m);
    }

    [Theory]
    [InlineData("incomes")]
    [InlineData("expenses")]
    public async Task Owner_CannotCreateEntryForAnotherLinkedMember(string resource)
    {
        var s = await SetupAsync();

        var response = await _owner.PostAsJsonAsync(
            s.EntriesUrl(resource),
            new CreateMonthEntryRequest { MemberId = s.FriendId, Description = "Not yours", Amount = 5m });

        await AssertNotYourEntryAsync(response);
        Assert.Empty(await ListAsync(s, resource));
    }

    [Fact]
    public async Task Owner_CannotUpdateOrDeleteAnotherLinkedMembersEntry()
    {
        var s = await SetupAsync();
        var theirs = await s.Friend.CreateEntryAsync(s.HouseholdId, s.MonthId, "incomes", s.FriendId, "Salary", 100m);
        var url = $"{s.EntriesUrl("incomes")}/{theirs.Id}";

        var update = await _owner.PutAsJsonAsync(url, new UpdateMonthEntryRequest { MemberId = s.FriendId, Description = "Edited", Amount = 1m });
        var delete = await _owner.DeleteAsync(url);

        await AssertNotYourEntryAsync(update);
        await AssertNotYourEntryAsync(delete);
        Assert.Equal("Salary", Assert.Single(await ListAsync(s, "incomes")).Description);
    }

    [Fact]
    public async Task Owner_CannotMoveUnlinkedMembersEntryToAnotherLinkedMember()
    {
        var s = await SetupAsync();
        var theirs = await _owner.CreateEntryAsync(s.HouseholdId, s.MonthId, "incomes", s.ChildId, "Allowance", 10m);

        var response = await _owner.PutAsJsonAsync(
            $"{s.EntriesUrl("incomes")}/{theirs.Id}",
            new UpdateMonthEntryRequest { MemberId = s.FriendId, Description = "Allowance", Amount = 10m });

        await AssertNotYourEntryAsync(response);
    }

    [Fact]
    public async Task ReadingEntries_StaysOpenToEveryMember()
    {
        var s = await SetupAsync();
        var theirs = await _owner.CreateEntryAsync(s.HouseholdId, s.MonthId, "incomes", s.OwnerId, "Salary", 100m);

        var list = await s.Friend.GetAsync(s.EntriesUrl("incomes"));
        var single = await s.Friend.GetAsync($"{s.EntriesUrl("incomes")}/{theirs.Id}");

        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        Assert.Equal(HttpStatusCode.OK, single.StatusCode);
    }

    [Fact]
    public async Task MissingMonthOrEntry_ReturnsNotFoundBeforeForbidden()
    {
        var s = await SetupAsync();
        var theirs = await _owner.CreateEntryAsync(s.HouseholdId, s.MonthId, "incomes", s.OwnerId, "Salary", 100m);
        var body = new UpdateMonthEntryRequest { MemberId = s.OwnerId, Description = "x", Amount = 1m };

        var noMonth = await s.Friend.PutAsJsonAsync(
            $"/api/households/{s.HouseholdId}/months/{Guid.NewGuid()}/incomes/{theirs.Id}", body);
        var noEntry = await s.Friend.PutAsJsonAsync($"{s.EntriesUrl("incomes")}/{Guid.NewGuid()}", body);
        var noEntryDelete = await s.Friend.DeleteAsync($"{s.EntriesUrl("incomes")}/{Guid.NewGuid()}");
        var createNoMonth = await s.Friend.PostAsJsonAsync(
            $"/api/households/{s.HouseholdId}/months/{Guid.NewGuid()}/incomes",
            new CreateMonthEntryRequest { MemberId = s.OwnerId, Description = "x", Amount = 1m });

        Assert.Equal(HttpStatusCode.NotFound, noMonth.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, noEntry.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, noEntryDelete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, createNoMonth.StatusCode);
    }

    [Fact]
    public async Task ForbiddenComesBeforeSettledAndParticipantChecks()
    {
        var s = await SetupAsync();
        var theirs = await _owner.CreateEntryAsync(s.HouseholdId, s.MonthId, "incomes", s.OwnerId, "Salary", 100m);
        await _owner.SettleMonthAsync(s.HouseholdId, s.MonthId);

        var response = await s.Friend.DeleteAsync($"{s.EntriesUrl("incomes")}/{theirs.Id}");

        await AssertNotYourEntryAsync(response);
    }

    [Fact]
    public async Task OwnEntryInSettledMonth_ReturnsSettledConflict()
    {
        var s = await SetupAsync();
        await _owner.SettleMonthAsync(s.HouseholdId, s.MonthId);

        var response = await s.Friend.PostAsJsonAsync(
            s.EntriesUrl("incomes"),
            new CreateMonthEntryRequest { MemberId = s.FriendId, Description = "Late", Amount = 5m });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Month.Settled", await response.ReadErrorCodeAsync());
    }

    [Fact]
    public async Task ForbiddenComesBeforeParticipantValidation()
    {
        var s = await SetupAsync();
        var outsider = await _owner.CreateMemberAsync(s.HouseholdId, "Late joiner"); // unlinked, not in the month

        var asFriend = await s.Friend.PostAsJsonAsync(
            s.EntriesUrl("incomes"),
            new CreateMonthEntryRequest { MemberId = outsider.Id, Description = "x", Amount = 1m });
        var asOwner = await _owner.PostAsJsonAsync(
            s.EntriesUrl("incomes"),
            new CreateMonthEntryRequest { MemberId = outsider.Id, Description = "x", Amount = 1m });

        await AssertNotYourEntryAsync(asFriend);
        Assert.Equal(HttpStatusCode.BadRequest, asOwner.StatusCode);
        Assert.Equal("Entry.MemberNotParticipant", await asOwner.ReadErrorCodeAsync());
    }

    private static async Task AssertNotYourEntryAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("Entry.NotYourEntry", await response.ReadErrorCodeAsync());
    }

    private static async Task<IReadOnlyList<MonthEntryResponse>> ListAsync(Scenario s, string resource) =>
        (await s.Owner.GetFromJsonAsync<PagedResponse<MonthEntryResponse>>($"{s.EntriesUrl(resource)}?pageSize=100"))!.Items;

    private async Task<Scenario> SetupAsync()
    {
        var household = await _owner.CreateHouseholdAsync();
        var members = await _owner.GetFromJsonAsync<PagedResponse<MemberResponse>>($"/api/households/{household.Id}/members");
        var ownerId = members!.Items.Single(m => m.Role == "Owner").Id;
        var child = await _owner.CreateMemberAsync(household.Id, "Child");
        var (friend, friendId) = await _factory.JoinAsNewMemberAsync(_owner, household.Id);
        var month = await _owner.CreateMonthAsync(household.Id, 2026, 12, 0m);
        return new Scenario(_owner, friend, household, month.Id, ownerId, friendId, child.Id);
    }

    private sealed record Scenario(
        HttpClient Owner,
        HttpClient Friend,
        HouseholdResponse Household,
        Guid MonthId,
        Guid OwnerId,
        Guid FriendId,
        Guid ChildId)
    {
        public Guid HouseholdId => Household.Id;

        public string EntriesUrl(string resource) => $"/api/households/{HouseholdId}/months/{MonthId}/{resource}";
    }
}
