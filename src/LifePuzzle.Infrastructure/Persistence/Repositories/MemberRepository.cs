using LifePuzzle.Application.Common;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Domain.Members;
using Microsoft.EntityFrameworkCore;

namespace LifePuzzle.Infrastructure.Persistence.Repositories;

public sealed class MemberRepository(AppDbContext dbContext) : IMemberRepository
{
    public Task<Member?> GetAsync(Guid householdId, Guid memberId, CancellationToken cancellationToken) =>
        dbContext.Members.SingleOrDefaultAsync(m => m.HouseholdId == householdId && m.Id == memberId, cancellationToken);

    public async Task<(IReadOnlyList<Member> Items, int TotalCount)> GetPagedAsync(Guid householdId, int skip, int take, CancellationToken cancellationToken)
    {
        var query = dbContext.Members.AsNoTracking()
            .Where(m => m.HouseholdId == householdId)
            .OrderBy(m => m.CreatedAtUtc)
            .ThenBy(m => m.Id);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query.Skip(skip).Take(take).ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<IReadOnlyList<Guid>> GetIdsAsync(Guid householdId, CancellationToken cancellationToken) =>
        await dbContext.Members.AsNoTracking()
            .Where(m => m.HouseholdId == householdId)
            .OrderBy(m => m.CreatedAtUtc)
            .ThenBy(m => m.Id)
            .Select(m => m.Id)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Guid>> GetAdultIdsAsync(Guid householdId, CancellationToken cancellationToken) =>
        await dbContext.Members.AsNoTracking()
            .Where(m => m.HouseholdId == householdId && m.Kind == MemberKind.Adult)
            .OrderBy(m => m.CreatedAtUtc)
            .ThenBy(m => m.Id)
            .Select(m => m.Id)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, string>> GetNamesAsync(IReadOnlyCollection<Guid> memberIds, CancellationToken cancellationToken) =>
        await dbContext.Members.AsNoTracking()
            .Where(m => memberIds.Contains(m.Id))
            .ToDictionaryAsync(m => m.Id, m => m.Name, cancellationToken);

    public Task<HouseholdMembership?> GetMembershipAsync(Guid householdId, string userId, CancellationToken cancellationToken) =>
        dbContext.Members.AsNoTracking()
            .Where(m => m.HouseholdId == householdId && m.UserId == userId)
            .Select(m => new HouseholdMembership(m.Id, m.Role))
            .SingleOrDefaultAsync(cancellationToken);

    public Task<Member?> GetByUserAsync(Guid householdId, string userId, CancellationToken cancellationToken) =>
        dbContext.Members.SingleOrDefaultAsync(m => m.HouseholdId == householdId && m.UserId == userId, cancellationToken);

    public Task<bool> IsLinkedToEmailAsync(Guid householdId, string normalizedEmail, CancellationToken cancellationToken) =>
        dbContext.Members.AnyAsync(m => m.HouseholdId == householdId && m.UserEmail == normalizedEmail, cancellationToken);

    public Task<bool> IsParticipantInAnyMonthAsync(Guid memberId, CancellationToken cancellationToken) =>
        dbContext.Months.AnyAsync(month => month.Participants.Any(p => p.MemberId == memberId), cancellationToken);

    public void Add(Member member) => dbContext.Members.Add(member);

    public void Remove(Member member) => dbContext.Members.Remove(member);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => dbContext.SaveChangesAsync(cancellationToken);
}
