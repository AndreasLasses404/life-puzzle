using LifePuzzle.Application.Common.Exceptions;
using LifePuzzle.Domain.Households;
using LifePuzzle.Domain.Members;
using LifePuzzle.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace LifePuzzle.IntegrationTests.Persistence;

public class PersistenceConflictTests : IClassFixture<IntegrationTestWebAppFactory>
{
    private readonly IntegrationTestWebAppFactory _factory;

    public PersistenceConflictTests(IntegrationTestWebAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task SaveChanges_UniqueViolation_ThrowsPersistenceConflict()
    {
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var household = Household.Create("Race");
        dbContext.Households.Add(household);
        dbContext.Members.Add(Member.CreateLinked(household.Id, "A", MemberRole.Member, "same-uid", "a@example.com"));
        dbContext.Members.Add(Member.CreateLinked(household.Id, "B", MemberRole.Member, "same-uid", "a@example.com"));

        await Assert.ThrowsAsync<PersistenceConflictException>(() => dbContext.SaveChangesAsync());
    }

    [Fact]
    public async Task SaveChanges_RowDeletedMeanwhile_ThrowsPersistenceConflict()
    {
        var household = Household.Create("Gone");
        using (var setup = _factory.Services.CreateScope())
        {
            var setupContext = setup.ServiceProvider.GetRequiredService<AppDbContext>();
            setupContext.Households.Add(household);
            await setupContext.SaveChangesAsync();
        }

        using var first = _factory.Services.CreateScope();
        using var second = _factory.Services.CreateScope();
        var firstContext = first.ServiceProvider.GetRequiredService<AppDbContext>();
        var secondContext = second.ServiceProvider.GetRequiredService<AppDbContext>();
        firstContext.Households.Remove(await firstContext.Households.FindAsync(household.Id) ?? throw new InvalidOperationException());
        secondContext.Households.Remove(await secondContext.Households.FindAsync(household.Id) ?? throw new InvalidOperationException());
        await firstContext.SaveChangesAsync();

        await Assert.ThrowsAsync<PersistenceConflictException>(() => secondContext.SaveChangesAsync());
    }

    [Fact]
    public async Task ParallelAcceptance_BothSucceed()
    {
        var owner = _factory.CreateClient();
        var household = await owner.CreateHouseholdAsync();
        var invitee = new Auth.TestUser($"uid-{Guid.NewGuid():N}", $"race-{Guid.NewGuid():N}@example.com", "Racer");
        var invitation = await owner.InviteAsync(household.Id, invitee.Email);
        var client = _factory.CreateClientFor(invitee);

        var responses = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ =>
            client.PostAsync($"/api/me/invitations/{invitation.Id}/acceptance", content: null)));

        Assert.All(responses, r => Assert.True(
            r.StatusCode is System.Net.HttpStatusCode.Created or System.Net.HttpStatusCode.NotFound,
            $"Unexpected {(int)r.StatusCode}"));
        Assert.Contains(responses, r => r.StatusCode == System.Net.HttpStatusCode.Created);
    }
}
