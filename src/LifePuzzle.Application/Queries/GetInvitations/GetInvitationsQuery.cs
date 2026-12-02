using LifePuzzle.Application.Common;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.Invitations;

namespace LifePuzzle.Application.Queries.GetInvitations;

public sealed class GetInvitationsQuery(
    IInvitationRepository invitationRepository) : IGetInvitationsQuery
{
    public async Task<Result<PagedResponse<InvitationResponse>>> ExecuteAsync(GetInvitationsRequest request, CancellationToken cancellationToken)
    {
        var page = await invitationRepository.GetPagedAsync(
            request.HouseholdId,
            request.Paging.SkipCount,
            request.Paging.NormalizedPageSize,
            cancellationToken);
        return page.ToPagedResponse(request.Paging, InvitationMapping.ToResponse);
    }
}
