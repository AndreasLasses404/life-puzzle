using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Queries.GetHouseholdMembership;
using LifePuzzle.Domain.Members;

namespace LifePuzzle.Application.Queries.GetHouseholdAccess;

public sealed class GetHouseholdAccessQuery(IGetHouseholdMembershipQuery membershipQuery, ICurrentUser currentUser)
    : IGetHouseholdAccessQuery
{
    public async Task<Result<MemberRole>> ExecuteAsync(HouseholdAccessRequest request, CancellationToken cancellationToken)
    {
        var membership = await membershipQuery.ExecuteAsync(
            new HouseholdMembershipRequest(request.HouseholdId, currentUser.UserId),
            cancellationToken);

        if (membership.IsFailure)
        {
            return membership;
        }

        if (request.OwnerRequired && membership.Value != MemberRole.Owner)
        {
            return Result.Failure<MemberRole>(HouseholdErrors.OwnerRequired());
        }

        return membership;
    }
}
