using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Repositories;

namespace LifePuzzle.Application.Services.DeleteHousehold;

public sealed class DeleteHouseholdService(IHouseholdRepository householdRepository) : IDeleteHouseholdService
{
    public async Task<Result<Unit>> ExecuteAsync(Guid request, CancellationToken cancellationToken)
    {
        var household = await householdRepository.GetByIdAsync(request, cancellationToken);
        if (household is null)
        {
            return Result.Failure<Unit>(HouseholdErrors.NotFound(request));
        }

        householdRepository.Remove(household);
        await householdRepository.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}
