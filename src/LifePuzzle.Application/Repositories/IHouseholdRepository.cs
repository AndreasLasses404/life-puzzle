using LifePuzzle.Domain.Households;

namespace LifePuzzle.Application.Repositories;

public interface IHouseholdRepository
{
    Task<Household?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken);

    Task<(IReadOnlyList<Household> Items, int TotalCount)> GetPagedAsync(int skip, int take, CancellationToken cancellationToken);

    void Add(Household household);

    void Remove(Household household);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
