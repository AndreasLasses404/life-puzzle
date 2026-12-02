using LifePuzzle.Contracts.Invitations;

namespace LifePuzzle.Application.Services.CreateInvitation;

public sealed record CreateInvitationCommand(Guid HouseholdId, CreateInvitationRequest Body);
