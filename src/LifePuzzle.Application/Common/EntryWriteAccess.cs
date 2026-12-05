using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Domain.Members;

namespace LifePuzzle.Application.Common;

/// <summary>
/// Who may write an income or expense: the member's own user, and the household owner for members nobody is
/// linked to yet. Shared by the create, update and delete entry services.
/// </summary>
public sealed class EntryWriteAccess(IMemberRepository memberRepository, ICurrentUser currentUser)
{
    /// <summary>Null when the caller may write entries of <paramref name="entryMemberId"/>, otherwise the error to return.</summary>
    public async Task<Error?> CheckAsync(Guid householdId, Guid entryMemberId, CancellationToken cancellationToken)
    {
        var caller = await memberRepository.GetMembershipAsync(householdId, currentUser.UserId, cancellationToken);
        if (caller is null)
        {
            return HouseholdErrors.NotFound(householdId);
        }

        if (caller.MemberId == entryMemberId)
        {
            return null;
        }

        if (caller.Role == MemberRole.Owner
            && await memberRepository.GetAsync(householdId, entryMemberId, cancellationToken) is { IsLinked: false })
        {
            return null;
        }

        return EntryErrors.NotYourEntry(entryMemberId);
    }
}
