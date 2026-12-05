using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Domain.Members;

namespace LifePuzzle.Application.Queries.GetHouseholdMembership;

public sealed class GetHouseholdMembershipQuery(IMemberRepository memberRepository) : IGetHouseholdMembershipQuery
{
    public async Task<Result<MemberRole>> ExecuteAsync(HouseholdMembershipRequest request, CancellationToken cancellationToken)
    {
        var membership = await memberRepository.GetMembershipAsync(request.HouseholdId, request.UserId, cancellationToken);
        return membership is null
            ? Result.Failure<MemberRole>(HouseholdErrors.NotFound(request.HouseholdId))
            : membership.Role;
    }
}
