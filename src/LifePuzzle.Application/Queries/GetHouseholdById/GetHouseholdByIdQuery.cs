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
        var role = await memberRepository.GetRoleAsync(request, currentUser.UserId, cancellationToken);

        return household is null || role is null
            ? Result.Failure<HouseholdResponse>(HouseholdErrors.NotFound(request))
            : household.ToResponse(role.Value);
    }
}
