using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Domain.Members;

namespace LifePuzzle.Application.Common;

/// <summary>
/// Who may write a schedule event: anyone for the whole household (no member) or for a child, otherwise only the
/// member's own user. Shared by the create, update and delete schedule event services.
/// </summary>
public sealed class ScheduleEventWriteAccess(IMemberRepository memberRepository, ICurrentUser currentUser)
{
    /// <summary>
    /// The caller's membership when they may write events of every one of <paramref name="eventMemberIds"/>
    /// (null meaning the whole household), otherwise the error to return.
    /// </summary>
    public async Task<Result<HouseholdMembership>> CheckAsync(
        Guid householdId,
        IReadOnlyCollection<Guid?> eventMemberIds,
        CancellationToken cancellationToken)
    {
        var caller = await memberRepository.GetMembershipAsync(householdId, currentUser.UserId, cancellationToken);
        if (caller is null)
        {
            return Result.Failure<HouseholdMembership>(HouseholdErrors.NotFound(householdId));
        }

        foreach (var memberId in eventMemberIds.OfType<Guid>().Distinct())
        {
            if (memberId == caller.MemberId)
            {
                continue;
            }

            if (await memberRepository.GetAsync(householdId, memberId, cancellationToken) is { Kind: MemberKind.Child })
            {
                continue;
            }

            return Result.Failure<HouseholdMembership>(ScheduleEventErrors.NotYourEvent(memberId));
        }

        return caller;
    }
}
