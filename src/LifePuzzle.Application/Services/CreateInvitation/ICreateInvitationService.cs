using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Invitations;

namespace LifePuzzle.Application.Services.CreateInvitation;

public interface ICreateInvitationService : IService<CreateInvitationCommand, InvitationResponse>
{
}
