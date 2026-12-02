namespace LifePuzzle.Contracts.Months;

public sealed record MonthResponse(
    Guid Id,
    Guid HouseholdId,
    int Year,
    int Month,
    decimal FoodBudget,
    IReadOnlyList<Guid> ParticipantIds,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? UpdatedAtUtc);
