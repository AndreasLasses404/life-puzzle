using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Common.Exceptions;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.Invitations;
using LifePuzzle.Domain.Common;
using LifePuzzle.Domain.Invitations;

namespace LifePuzzle.Application.Services.CreateInvitation;

public sealed class CreateInvitationService(
    IMemberRepository memberRepository,
    IInvitationRepository invitationRepository,
    ICurrentUser currentUser) : ICreateInvitationService
{
    public async Task<Result<InvitationResponse>> ExecuteAsync(CreateInvitationCommand request, CancellationToken cancellationToken)
    {
        var (householdId, body) = (request.HouseholdId, request.Body);

        if (body.MemberId is { } memberId)
        {
            var member = await memberRepository.GetAsync(householdId, memberId, cancellationToken);
            if (member is null || member.IsLinked)
            {
                return Result.Failure<InvitationResponse>(InvitationErrors.InvalidMember(memberId));
            }
        }

        var normalizedEmail = EmailAddress.Normalize(body.Email);
        if (await memberRepository.IsLinkedToEmailAsync(householdId, normalizedEmail, cancellationToken))
        {
            return Result.Failure<InvitationResponse>(InvitationErrors.AlreadyMember());
        }

        if (await invitationRepository.ExistsAsync(householdId, normalizedEmail, cancellationToken))
        {
            return Result.Failure<InvitationResponse>(InvitationErrors.AlreadyExists());
        }

        var invitation = Invitation.Create(householdId, body.Email, body.MemberId, currentUser.UserId);
        invitationRepository.Add(invitation);
        try
        {
            await invitationRepository.SaveChangesAsync(cancellationToken);
        }
        catch (PersistenceConflictException)
        {
            // The same invitation was created concurrently (e.g. a double click); the unique index caught it.
            return Result.Failure<InvitationResponse>(InvitationErrors.AlreadyExists());
        }

        return invitation.ToResponse();
    }
}
