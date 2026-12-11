using LifePuzzle.Contracts.Settlements;
using LifePuzzle.Domain.Entries;
using LifePuzzle.Domain.Months;

namespace LifePuzzle.Application.Settlements;

/// <summary>
/// Loads a month's entries and computes its settlement. Shared by every read that shows a settlement.
/// </summary>
public interface IMonthSettlementLoader
{
    Task<MonthSettlement> LoadAsync(Month month, CancellationToken cancellationToken);

    /// <summary>
    /// Settlements for several months with a fixed number of queries (one for all entries, one for all names),
    /// keyed by month id.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, SettlementResponse>> LoadManyAsync(IReadOnlyList<Month> months, CancellationToken cancellationToken);
}

public sealed record MonthSettlement(IReadOnlyList<MonthEntry> Entries, SettlementResponse Settlement);
