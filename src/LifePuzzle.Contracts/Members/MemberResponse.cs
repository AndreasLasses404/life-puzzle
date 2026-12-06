namespace LifePuzzle.Contracts.Members;

/// <param name="Role">"Owner" or "Member".</param>
/// <param name="Kind">"Adult" or "Child". Children are left out of a new month's default participants.</param>
/// <param name="IsLinked">Whether a signed-in user is this member.</param>
public sealed record MemberResponse(
    Guid Id,
    Guid HouseholdId,
    string Name,
    string Role,
    string Kind,
    bool IsLinked,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? UpdatedAtUtc);
