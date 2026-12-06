using LifePuzzle.Application.Common;
using LifePuzzle.Domain.Members;

namespace LifePuzzle.Application.Repositories;

/// <summary>
/// All member data the budget features need goes through this interface. It is the seam to replace
/// with a client if households/membership move to a separate service.
/// </summary>
public interface IMemberRepository
{
    Task<Member?> GetAsync(Guid householdId, Guid memberId, CancellationToken cancellationToken);

    Task<(IReadOnlyList<Member> Items, int TotalCount)> GetPagedAsync(Guid householdId, int skip, int take, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> GetIdsAsync(Guid householdId, CancellationToken cancellationToken);

    /// <summary>The ids of the household's adult members, in the same order as <see cref="GetIdsAsync"/>.</summary>
    Task<IReadOnlyList<Guid>> GetAdultIdsAsync(Guid householdId, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, string>> GetNamesAsync(IReadOnlyCollection<Guid> memberIds, CancellationToken cancellationToken);

    /// <summary>The user's member and role in the household, or null when they are not a member of it.</summary>
    Task<HouseholdMembership?> GetMembershipAsync(Guid householdId, string userId, CancellationToken cancellationToken);

    /// <summary>The tracked member linked to the user in the household, if any.</summary>
    Task<Member?> GetByUserAsync(Guid householdId, string userId, CancellationToken cancellationToken);

    Task<bool> IsLinkedToEmailAsync(Guid householdId, string normalizedEmail, CancellationToken cancellationToken);

    Task<bool> IsParticipantInAnyMonthAsync(Guid memberId, CancellationToken cancellationToken);

    void Add(Member member);

    void Remove(Member member);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
