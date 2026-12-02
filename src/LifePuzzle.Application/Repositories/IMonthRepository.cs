using LifePuzzle.Domain.Months;

namespace LifePuzzle.Application.Repositories;

public interface IMonthRepository
{
    /// <summary>Returns the tracked month (with participants) only if it belongs to the household.</summary>
    Task<Month?> GetAsync(Guid householdId, Guid monthId, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(Guid householdId, int year, int monthNumber, CancellationToken cancellationToken);

    /// <summary>Newest first (year, then month, descending).</summary>
    Task<(IReadOnlyList<Month> Items, int TotalCount)> GetPagedAsync(Guid householdId, int skip, int take, CancellationToken cancellationToken);

    void Add(Month month);

    void Remove(Month month);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
