using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.Invitations;

namespace LifePuzzle.Application.Queries.GetMyInvitations;

/// <summary>Pending invitations for the signed-in user's email, across households.</summary>
public interface IGetMyInvitationsQuery : IQuery<PagedRequest, PagedResponse<MyInvitationResponse>>
{
}
