using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Repositories;

namespace LifePuzzle.Application.Services.DeleteInvitation;

public sealed class DeleteInvitationService(
    IInvitationRepository invitationRepository) : IDeleteInvitationService
{
    public async Task<Result<Unit>> ExecuteAsync(InvitationKey request, CancellationToken cancellationToken)
    {
        var invitation = await invitationRepository.GetAsync(request.HouseholdId, request.InvitationId, cancellationToken);
        if (invitation is null)
        {
            return Result.Failure<Unit>(InvitationErrors.NotFound(request.InvitationId));
        }

        invitationRepository.Remove(invitation);
        await invitationRepository.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}
