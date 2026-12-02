using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.Households;
using LifePuzzle.Domain.Members;

namespace LifePuzzle.Application.Services.UpdateHousehold;

public sealed class UpdateHouseholdService(IHouseholdRepository householdRepository) : IUpdateHouseholdService
{
    public async Task<Result<HouseholdResponse>> ExecuteAsync(UpdateHouseholdCommand request, CancellationToken cancellationToken)
    {
        var household = await householdRepository.GetByIdAsync(request.HouseholdId, cancellationToken);
        if (household is null)
        {
            return Result.Failure<HouseholdResponse>(HouseholdErrors.NotFound(request.HouseholdId));
        }

        household.Rename(request.Body.Name);
        await householdRepository.SaveChangesAsync(cancellationToken);
        // Only owners reach this service (see the household access check).
        return household.ToResponse(MemberRole.Owner);
    }
}
