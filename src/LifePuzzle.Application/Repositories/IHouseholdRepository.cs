using LifePuzzle.Domain.Households;
using LifePuzzle.Domain.Members;

namespace LifePuzzle.Application.Repositories;

public interface IHouseholdRepository
{
    Task<Household?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken);

    Task<(IReadOnlyList<Household> Items, int TotalCount)> GetPagedAsync(int skip, int take, CancellationToken cancellationToken);

    /// <summary>Households where the user is a member, with their role, oldest first.</summary>
    Task<(IReadOnlyList<(Household Household, MemberRole Role)> Items, int TotalCount)> GetPagedForUserAsync(
        string userId,
        int skip,
        int take,
        CancellationToken cancellationToken);

    void Add(Household household);

    void Remove(Household household);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
