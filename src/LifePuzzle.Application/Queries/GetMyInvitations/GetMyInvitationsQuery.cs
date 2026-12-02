using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.Invitations;

namespace LifePuzzle.Application.Queries.GetMyInvitations;

public sealed class GetMyInvitationsQuery(
    IInvitationRepository invitationRepository,
    ICurrentUser currentUser) : IGetMyInvitationsQuery
{
    public async Task<Result<PagedResponse<MyInvitationResponse>>> ExecuteAsync(PagedRequest request, CancellationToken cancellationToken)
    {
        if (!currentUser.EmailVerified)
        {
            return Result.Failure<PagedResponse<MyInvitationResponse>>(InvitationErrors.EmailNotVerified());
        }

        var page = await invitationRepository.GetPagedForEmailAsync(
            currentUser.Email,
            request.SkipCount,
            request.NormalizedPageSize,
            cancellationToken);
        return page.ToPagedResponse(request, InvitationMapping.ToMyResponse);
    }
}
