namespace LifePuzzle.Contracts.Households;

/// <param name="Currency">Three-letter uppercase ISO 4217 code amounts are shown in, e.g. "SEK". Display only: nothing is converted.</param>
/// <param name="Role">The caller's role in the household: "Owner" or "Member".</param>
/// <param name="MemberId">The caller's own member in the household.</param>
public sealed record HouseholdResponse(
    Guid Id,
    string Name,
    string Currency,
    string Role,
    Guid MemberId,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? UpdatedAtUtc);
