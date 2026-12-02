namespace LifePuzzle.Contracts.Members;

public sealed record MemberResponse(
    Guid Id,
    Guid HouseholdId,
    string Name,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? UpdatedAtUtc);
