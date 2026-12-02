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
}

public sealed record MonthSettlement(IReadOnlyList<MonthEntry> Entries, SettlementResponse Settlement);
