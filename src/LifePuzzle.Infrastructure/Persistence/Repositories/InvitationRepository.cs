using LifePuzzle.Application.Repositories;
using LifePuzzle.Domain.Invitations;
using Microsoft.EntityFrameworkCore;

namespace LifePuzzle.Infrastructure.Persistence.Repositories;

public sealed class InvitationRepository(AppDbContext dbContext) : IInvitationRepository
{
    public Task<Invitation?> GetAsync(Guid householdId, Guid invitationId, CancellationToken cancellationToken) =>
        dbContext.Invitations.SingleOrDefaultAsync(i => i.HouseholdId == householdId && i.Id == invitationId, cancellationToken);

    public Task<Invitation?> GetByIdAsync(Guid invitationId, CancellationToken cancellationToken) =>
        dbContext.Invitations.SingleOrDefaultAsync(i => i.Id == invitationId, cancellationToken);

    public async Task<(IReadOnlyList<Invitation> Items, int TotalCount)> GetPagedAsync(Guid householdId, int skip, int take, CancellationToken cancellationToken)
    {
        var query = dbContext.Invitations.AsNoTracking()
            .Where(i => i.HouseholdId == householdId)
            .OrderBy(i => i.CreatedAtUtc)
            .ThenBy(i => i.Id);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query.Skip(skip).Take(take).ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public Task<bool> ExistsAsync(Guid householdId, string normalizedEmail, CancellationToken cancellationToken) =>
        dbContext.Invitations.AnyAsync(i => i.HouseholdId == householdId && i.NormalizedEmail == normalizedEmail, cancellationToken);

    public async Task<(IReadOnlyList<(Invitation Invitation, string HouseholdName)> Items, int TotalCount)> GetPagedForEmailAsync(
        string normalizedEmail,
        int skip,
        int take,
        CancellationToken cancellationToken)
    {
        var query =
            from invitation in dbContext.Invitations.AsNoTracking()
            join household in dbContext.Households.AsNoTracking() on invitation.HouseholdId equals household.Id
            where invitation.NormalizedEmail == normalizedEmail
            orderby invitation.CreatedAtUtc, invitation.Id
            select new { Invitation = invitation, HouseholdName = household.Name };

        var totalCount = await query.CountAsync(cancellationToken);
        var rows = await query.Skip(skip).Take(take).ToListAsync(cancellationToken);

        return (rows.Select(r => (r.Invitation, r.HouseholdName)).ToList(), totalCount);
    }

    public void Add(Invitation invitation) => dbContext.Invitations.Add(invitation);

    public void Remove(Invitation invitation) => dbContext.Invitations.Remove(invitation);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => dbContext.SaveChangesAsync(cancellationToken);
}
