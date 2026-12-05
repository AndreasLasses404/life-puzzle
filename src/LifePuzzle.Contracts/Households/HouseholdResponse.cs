namespace LifePuzzle.Contracts.Households;

/// <param name="Role">The caller's role in the household: "Owner" or "Member".</param>
/// <param name="MemberId">The caller's own member in the household.</param>
public sealed record HouseholdResponse(
    Guid Id,
    string Name,
    string Role,
    Guid MemberId,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? UpdatedAtUtc);
