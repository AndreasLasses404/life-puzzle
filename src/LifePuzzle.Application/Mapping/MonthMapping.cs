using LifePuzzle.Contracts.Entries;
using LifePuzzle.Contracts.Months;
using LifePuzzle.Contracts.Settlements;
using LifePuzzle.Domain.Months;

namespace LifePuzzle.Application.Mapping;

public static class MonthMapping
{
    public static MonthResponse ToResponse(this Month month) =>
        new(
            month.Id,
            month.HouseholdId,
            month.Year,
            month.MonthNumber,
            month.FoodBudget,
            month.ParticipantIds.ToList(),
            month.Status.ToString(),
            month.SettledAtUtc,
            month.CopiedFromMonthId,
            month.CreatedAtUtc,
            month.UpdatedAtUtc);

    public static MonthListItemResponse ToListItemResponse(this Month month, SettlementResponse settlement) =>
        new(
            month.Id,
            month.HouseholdId,
            month.Year,
            month.MonthNumber,
            month.FoodBudget,
            month.ParticipantIds.ToList(),
            month.Status.ToString(),
            month.SettledAtUtc,
            month.CopiedFromMonthId,
            month.CreatedAtUtc,
            month.UpdatedAtUtc,
            settlement);

    public static MonthDetailResponse ToDetailResponse(
        this Month month,
        IReadOnlyList<MonthEntryResponse> incomes,
        IReadOnlyList<MonthEntryResponse> expenses,
        SettlementResponse settlement) =>
        new(
            month.Id,
            month.HouseholdId,
            month.Year,
            month.MonthNumber,
            month.FoodBudget,
            month.ParticipantIds.ToList(),
            month.Status.ToString(),
            month.SettledAtUtc,
            month.CopiedFromMonthId,
            incomes,
            expenses,
            settlement,
            month.CreatedAtUtc,
            month.UpdatedAtUtc);
}
