using LifePuzzle.Application.Common;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.Households;
using LifePuzzle.Domain.Households;

namespace LifePuzzle.Application.Services.CreateHousehold;

public sealed class CreateHouseholdService(IHouseholdRepository householdRepository) : ICreateHouseholdService
{
    public async Task<Result<HouseholdResponse>> ExecuteAsync(CreateHouseholdRequest request, CancellationToken cancellationToken)
    {
        var household = Household.Create(request.Name);
        householdRepository.Add(household);
        await householdRepository.SaveChangesAsync(cancellationToken);
        return household.ToResponse();
    }
}
