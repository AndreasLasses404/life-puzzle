namespace LifePuzzle.Contracts.Households;

public sealed record HouseholdResponse(
    Guid Id,
    string Name,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? UpdatedAtUtc);
