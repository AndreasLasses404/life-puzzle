using LifePuzzle.Application.Common;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Domain.Households;
using LifePuzzle.Domain.Members;
using Microsoft.EntityFrameworkCore;

namespace LifePuzzle.Infrastructure.Persistence.Repositories;

public sealed class HouseholdRepository(AppDbContext dbContext) : IHouseholdRepository
{
    public Task<Household?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Households.SingleOrDefaultAsync(h => h.Id == id, cancellationToken);

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Households.AnyAsync(h => h.Id == id, cancellationToken);

    public async Task<(IReadOnlyList<Household> Items, int TotalCount)> GetPagedAsync(int skip, int take, CancellationToken cancellationToken)
    {
        var query = dbContext.Households.AsNoTracking().OrderBy(h => h.CreatedAtUtc).ThenBy(h => h.Id);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query.Skip(skip).Take(take).ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<(IReadOnlyList<(Household Household, HouseholdMembership Membership)> Items, int TotalCount)> GetPagedForUserAsync(
        string userId,
        int skip,
        int take,
        CancellationToken cancellationToken)
    {
        var query =
            from household in dbContext.Households.AsNoTracking()
            join member in dbContext.Members.AsNoTracking() on household.Id equals member.HouseholdId
            where member.UserId == userId
            orderby household.CreatedAtUtc, household.Id
            select new { Household = household, MemberId = member.Id, member.Role };

        var totalCount = await query.CountAsync(cancellationToken);
        var rows = await query.Skip(skip).Take(take).ToListAsync(cancellationToken);

        return (rows.Select(r => (r.Household, new HouseholdMembership(r.MemberId, r.Role))).ToList(), totalCount);
    }

    public void Add(Household household) => dbContext.Households.Add(household);

    public void Remove(Household household) => dbContext.Households.Remove(household);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => dbContext.SaveChangesAsync(cancellationToken);
}
