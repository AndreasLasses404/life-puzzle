using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Common.Exceptions;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.Households;
using LifePuzzle.Domain.Invitations;
using LifePuzzle.Domain.Members;

namespace LifePuzzle.Application.Services.AcceptInvitation;

public sealed class AcceptInvitationService(
    IInvitationRepository invitationRepository,
    IMemberRepository memberRepository,
    IHouseholdRepository householdRepository,
    ICurrentUser currentUser) : IAcceptInvitationService
{
    public async Task<Result<HouseholdResponse>> ExecuteAsync(Guid request, CancellationToken cancellationToken)
    {
        var invitation = await invitationRepository.GetByIdAsync(request, cancellationToken);
        if (invitation is null || !invitation.IsFor(currentUser.Email))
        {
            return Result.Failure<HouseholdResponse>(InvitationErrors.NotFound(request));
        }

        if (!currentUser.EmailVerified)
        {
            return Result.Failure<HouseholdResponse>(InvitationErrors.EmailNotVerified());
        }

        var household = await householdRepository.GetByIdAsync(invitation.HouseholdId, cancellationToken);
        if (household is null)
        {
            return Result.Failure<HouseholdResponse>(InvitationErrors.NotFound(request));
        }

        var existing = await memberRepository.GetByUserAsync(invitation.HouseholdId, currentUser.UserId, cancellationToken);
        var member = existing ?? await JoinAsync(invitation, cancellationToken);

        invitationRepository.Remove(invitation);

        try
        {
            // The invitation and member repositories share the request's unit of work: one save.
            await invitationRepository.SaveChangesAsync(cancellationToken);
        }
        catch (PersistenceConflictException)
        {
            // A concurrent acceptance (another tab, a retried request) got there first. If the caller is
            // now a member, the outcome they asked for has happened.
            var joined = await memberRepository.GetMembershipAsync(household.Id, currentUser.UserId, cancellationToken);
            if (joined is null)
            {
                throw;
            }

            return household.ToResponse(joined);
        }

        return household.ToResponse(new HouseholdMembership(member.Id, member.Role));
    }

    // Become the member the owner chose, if that member is still unlinked; otherwise join as a new member.
    private async Task<Member> JoinAsync(Invitation invitation, CancellationToken cancellationToken)
    {
        var chosen = invitation.MemberId is { } memberId
            ? await memberRepository.GetAsync(invitation.HouseholdId, memberId, cancellationToken)
            : null;

        if (chosen is { IsLinked: false })
        {
            chosen.LinkUser(currentUser.UserId, currentUser.Email);
            return chosen;
        }

        var member = Member.CreateLinked(
            invitation.HouseholdId,
            currentUser.DisplayName,
            MemberRole.Member,
            currentUser.UserId,
            currentUser.Email);
        memberRepository.Add(member);
        return member;
    }
}
