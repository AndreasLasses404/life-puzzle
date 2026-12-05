using LifePuzzle.Contracts.Entries;
using LifePuzzle.Contracts.Settlements;

namespace LifePuzzle.Contracts.Months;

/// <param name="Status">"New", "Open" or "Settled". Settled means all the month's payments are done; the month is locked.</param>
/// <param name="SettledAtUtc">When the month was settled; null unless Status is "Settled".</param>
/// <param name="CopiedFromMonthId">The month this one was copied from, or null.</param>
public sealed record MonthDetailResponse(
    Guid Id,
    Guid HouseholdId,
    int Year,
    int Month,
    decimal FoodBudget,
    IReadOnlyList<Guid> ParticipantIds,
    string Status,
    DateTimeOffset? SettledAtUtc,
    Guid? CopiedFromMonthId,
    IReadOnlyList<MonthEntryResponse> Incomes,
    IReadOnlyList<MonthEntryResponse> Expenses,
    SettlementResponse Settlement,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? UpdatedAtUtc);
