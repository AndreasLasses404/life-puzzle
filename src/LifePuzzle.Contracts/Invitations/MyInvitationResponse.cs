namespace LifePuzzle.Contracts.Invitations;

/// <summary>A pending invitation for the signed-in user.</summary>
public sealed record MyInvitationResponse(
    Guid Id,
    Guid HouseholdId,
    string HouseholdName,
    DateTimeOffset CreatedAtUtc);
