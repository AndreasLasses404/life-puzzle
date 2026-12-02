namespace LifePuzzle.Contracts.Invitations;

public sealed record InvitationResponse(
    Guid Id,
    Guid HouseholdId,
    string Email,
    Guid? MemberId,
    DateTimeOffset CreatedAtUtc);
