using LifePuzzle.Application.Common;
using LifePuzzle.Domain.Households;

namespace LifePuzzle.Application.Repositories;

public interface IHouseholdRepository
{
    Task<Household?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken);

    Task<(IReadOnlyList<Household> Items, int TotalCount)> GetPagedAsync(int skip, int take, CancellationToken cancellationToken);

    /// <summary>Households where the user is a member, with their membership, oldest first.</summary>
    Task<(IReadOnlyList<(Household Household, HouseholdMembership Membership)> Items, int TotalCount)> GetPagedForUserAsync(
        string userId,
        int skip,
        int take,
        CancellationToken cancellationToken);

    void Add(Household household);

    void Remove(Household household);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
