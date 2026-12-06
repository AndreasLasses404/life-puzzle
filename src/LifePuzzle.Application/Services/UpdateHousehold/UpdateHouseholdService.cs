using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.Households;

namespace LifePuzzle.Application.Services.UpdateHousehold;

public sealed class UpdateHouseholdService(
    IHouseholdRepository householdRepository,
    IMemberRepository memberRepository,
    ICurrentUser currentUser) : IUpdateHouseholdService
{
    public async Task<Result<HouseholdResponse>> ExecuteAsync(UpdateHouseholdCommand request, CancellationToken cancellationToken)
    {
        var household = await householdRepository.GetByIdAsync(request.HouseholdId, cancellationToken);
        if (household is null)
        {
            return Result.Failure<HouseholdResponse>(HouseholdErrors.NotFound(request.HouseholdId));
        }

        // The household access check lets only members (owners) reach this service, so the caller is a member.
        var caller = await memberRepository.GetMembershipAsync(household.Id, currentUser.UserId, cancellationToken);
        if (caller is null)
        {
            return Result.Failure<HouseholdResponse>(HouseholdErrors.NotFound(request.HouseholdId));
        }

        household.Rename(request.Body.Name);
        if (request.Body.Currency is { } currency)
        {
            household.ChangeCurrency(currency);
        }

        await householdRepository.SaveChangesAsync(cancellationToken);
        return household.ToResponse(caller);
    }
}
