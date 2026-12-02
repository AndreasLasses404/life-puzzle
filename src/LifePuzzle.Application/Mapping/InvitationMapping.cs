using LifePuzzle.Contracts.Invitations;
using LifePuzzle.Domain.Invitations;

namespace LifePuzzle.Application.Mapping;

public static class InvitationMapping
{
    public static InvitationResponse ToResponse(this Invitation invitation) =>
        new(invitation.Id, invitation.HouseholdId, invitation.Email, invitation.MemberId, invitation.CreatedAtUtc);

    public static MyInvitationResponse ToMyResponse(this (Invitation Invitation, string HouseholdName) row) =>
        new(row.Invitation.Id, row.Invitation.HouseholdId, row.HouseholdName, row.Invitation.CreatedAtUtc);
}
