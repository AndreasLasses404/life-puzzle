using LifePuzzle.Contracts.Settlements;

namespace LifePuzzle.Contracts.Months;

/// <summary>A month as shown in the months list: the month fields plus its settlement.</summary>
/// <param name="Status">"New", "Open" or "Settled". Settled means all the month's payments are done; the month is locked.</param>
/// <param name="SettledAtUtc">When the month was settled; null unless Status is "Settled".</param>
/// <param name="CopiedFromMonthId">The month this one was copied from, or null.</param>
/// <param name="Settlement">The month's settlement, calculated from its current entries (same as the month detail's settlement).</param>
public sealed record MonthListItemResponse(
    Guid Id,
    Guid HouseholdId,
    int Year,
    int Month,
    decimal FoodBudget,
    IReadOnlyList<Guid> ParticipantIds,
    string Status,
    DateTimeOffset? SettledAtUtc,
    Guid? CopiedFromMonthId,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? UpdatedAtUtc,
    SettlementResponse Settlement);
