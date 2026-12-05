using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.Households;

namespace LifePuzzle.Application.Queries.GetHouseholdById;

public sealed class GetHouseholdByIdQuery(
    IHouseholdRepository householdRepository,
    IMemberRepository memberRepository,
    ICurrentUser currentUser) : IGetHouseholdByIdQuery
{
    public async Task<Result<HouseholdResponse>> ExecuteAsync(Guid request, CancellationToken cancellationToken)
    {
        var household = await householdRepository.GetByIdAsync(request, cancellationToken);
        var membership = await memberRepository.GetMembershipAsync(request, currentUser.UserId, cancellationToken);

        return household is null || membership is null
            ? Result.Failure<HouseholdResponse>(HouseholdErrors.NotFound(request))
            : household.ToResponse(membership.Role);
    }
}
