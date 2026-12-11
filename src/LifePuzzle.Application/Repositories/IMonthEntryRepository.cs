using LifePuzzle.Domain.Entries;

namespace LifePuzzle.Application.Repositories;

public interface IMonthEntryRepository
{
    Task<MonthEntry?> GetAsync(Guid monthId, EntryKind kind, Guid entryId, CancellationToken cancellationToken);

    Task<(IReadOnlyList<MonthEntry> Items, int TotalCount)> GetPagedAsync(Guid monthId, EntryKind kind, int skip, int take, CancellationToken cancellationToken);

    /// <summary>All entries of both kinds, oldest first, untracked.</summary>
    Task<IReadOnlyList<MonthEntry>> GetByMonthAsync(Guid monthId, CancellationToken cancellationToken);

    /// <summary>All entries of both kinds for the given months in one query, oldest first, untracked.</summary>
    Task<IReadOnlyList<MonthEntry>> GetByMonthsAsync(IReadOnlyCollection<Guid> monthIds, CancellationToken cancellationToken);

    Task<IReadOnlySet<Guid>> GetMemberIdsWithEntriesAsync(Guid monthId, CancellationToken cancellationToken);

    void Add(MonthEntry entry);

    void Remove(MonthEntry entry);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
