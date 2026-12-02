using LifePuzzle.Contracts.Entries;
using LifePuzzle.Contracts.Settlements;

namespace LifePuzzle.Contracts.Months;

public sealed record MonthDetailResponse(
    Guid Id,
    Guid HouseholdId,
    int Year,
    int Month,
    decimal FoodBudget,
    IReadOnlyList<Guid> ParticipantIds,
    IReadOnlyList<MonthEntryResponse> Incomes,
    IReadOnlyList<MonthEntryResponse> Expenses,
    SettlementResponse Settlement,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? UpdatedAtUtc);
