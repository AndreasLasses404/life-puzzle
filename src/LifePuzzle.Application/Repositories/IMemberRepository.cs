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

    Task<IReadOnlyDictionary<Guid, string>> GetNamesAsync(IReadOnlyCollection<Guid> memberIds, CancellationToken cancellationToken);

    Task<bool> IsParticipantInAnyMonthAsync(Guid memberId, CancellationToken cancellationToken);

    void Add(Member member);

    void Remove(Member member);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
