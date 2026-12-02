using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.Invitations;

namespace LifePuzzle.Application.Queries.GetInvitationById;

public sealed class GetInvitationByIdQuery(
    IInvitationRepository invitationRepository) : IGetInvitationByIdQuery
{
    public async Task<Result<InvitationResponse>> ExecuteAsync(InvitationKey request, CancellationToken cancellationToken)
    {
        var invitation = await invitationRepository.GetAsync(request.HouseholdId, request.InvitationId, cancellationToken);
        return invitation is null
            ? Result.Failure<InvitationResponse>(InvitationErrors.NotFound(request.InvitationId))
            : invitation.ToResponse();
    }
}
