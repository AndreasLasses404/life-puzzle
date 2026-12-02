using System.Net;
using System.Net.Http.Json;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.Members;
using LifePuzzle.Contracts.Months;
using LifePuzzle.Domain.Members;
using LifePuzzle.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace LifePuzzle.IntegrationTests.Auth;

public class UnlinkMemberTests : IClassFixture<IntegrationTestWebAppFactory>
{
    private readonly IntegrationTestWebAppFactory _factory;
    private readonly HttpClient _owner;
    private readonly HttpClient _wife;

    public UnlinkMemberTests(IntegrationTestWebAppFactory factory)
    {
        _factory = factory;
        _owner = factory.CreateClient();
        _wife = factory.CreateClientFor(TestUser.Wife);
    }

    [Fact]
    public async Task UnlinkedMember_LosesAccessButKeepsEntries()
    {
        var (householdId, ownerMemberId) = await CreateHouseholdAsync();
        var wifeMemberId = await SeedLinkedMemberAsync(householdId, TestUser.Wife);
        var month = await _owner.CreateMonthAsync(householdId, 2026, 12, 0m, [ownerMemberId, wifeMemberId]);
        await _owner.CreateEntryAsync(householdId, month.Id, "incomes", wifeMemberId, "Salary", 1000m);
        var monthUrl = $"/api/households/{householdId}/months/{month.Id}";
        Assert.Equal(HttpStatusCode.OK, (await _wife.GetAsync(monthUrl)).StatusCode);

        var unlink = await _owner.DeleteAsync($"/api/households/{householdId}/members/{wifeMemberId}/user-link");

        Assert.Equal(HttpStatusCode.NoContent, unlink.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _wife.GetAsync(monthUrl)).StatusCode);
        var detail = await _owner.GetFromJsonAsync<MonthDetailResponse>(monthUrl);
        Assert.Contains(detail!.Incomes, i => i.MemberId == wifeMemberId);
        Assert.Contains(detail.Settlement.Members, m => m.MemberId == wifeMemberId);
        var wife = await _owner.GetFromJsonAsync<MemberResponse>($"/api/households/{householdId}/members/{wifeMemberId}");
        Assert.False(wife!.IsLinked);
    }

    [Fact]
    public async Task UnlinkMember_ByMember_ReturnsForbidden()
    {
        var (householdId, ownerMemberId) = await CreateHouseholdAsync();
        await SeedLinkedMemberAsync(householdId, TestUser.Wife);

        var response = await _wife.DeleteAsync($"/api/households/{householdId}/members/{ownerMemberId}/user-link");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task UnlinkOwner_ReturnsConflict()
    {
        var (householdId, ownerMemberId) = await CreateHouseholdAsync();

        var response = await _owner.DeleteAsync($"/api/households/{householdId}/members/{ownerMemberId}/user-link");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    private async Task<(Guid HouseholdId, Guid OwnerMemberId)> CreateHouseholdAsync()
    {
        var household = await _owner.CreateHouseholdAsync();
        var members = await _owner.GetFromJsonAsync<PagedResponse<MemberResponse>>($"/api/households/{household.Id}/members");
        return (household.Id, members!.Items.Single(m => m.Role == "Owner").Id);
    }

    // Invitations (the normal way to link someone) come later; seed a linked member directly.
    private async Task<Guid> SeedLinkedMemberAsync(Guid householdId, TestUser user)
    {
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var member = Member.CreateLinked(householdId, user.Name, MemberRole.Member, user.Uid, user.Email);
        dbContext.Members.Add(member);
        await dbContext.SaveChangesAsync();
        return member.Id;
    }
}
