namespace LifePuzzle.Contracts.Households;

/// <param name="Role">The caller's role in the household: "Owner" or "Member".</param>
public sealed record HouseholdResponse(
    Guid Id,
    string Name,
    string Role,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? UpdatedAtUtc);
