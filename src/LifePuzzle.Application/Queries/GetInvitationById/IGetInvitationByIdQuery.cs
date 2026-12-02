using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Invitations;

namespace LifePuzzle.Application.Queries.GetInvitationById;

public interface IGetInvitationByIdQuery : IQuery<InvitationKey, InvitationResponse>
{
}
