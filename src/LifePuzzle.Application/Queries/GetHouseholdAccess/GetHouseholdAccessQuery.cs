using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Domain.Members;

namespace LifePuzzle.Application.Queries.GetHouseholdAccess;

public sealed class GetHouseholdAccessQuery(IMemberRepository memberRepository, ICurrentUser currentUser)
    : IGetHouseholdAccessQuery
{
    public async Task<Result<MemberRole>> ExecuteAsync(HouseholdAccessRequest request, CancellationToken cancellationToken)
    {
        var role = await memberRepository.GetRoleAsync(request.HouseholdId, currentUser.UserId, cancellationToken);

        if (role is null)
        {
            return Result.Failure<MemberRole>(HouseholdErrors.NotFound(request.HouseholdId));
        }

        if (request.OwnerRequired && role != MemberRole.Owner)
        {
            return Result.Failure<MemberRole>(HouseholdErrors.OwnerRequired());
        }

        return role.Value;
    }
}
