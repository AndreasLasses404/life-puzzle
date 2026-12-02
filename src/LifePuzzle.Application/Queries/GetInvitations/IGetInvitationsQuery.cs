using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.Invitations;

namespace LifePuzzle.Application.Queries.GetInvitations;

public interface IGetInvitationsQuery : IQuery<GetInvitationsRequest, PagedResponse<InvitationResponse>>
{
}
