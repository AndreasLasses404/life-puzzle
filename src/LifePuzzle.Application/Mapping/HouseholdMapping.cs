using LifePuzzle.Contracts.Households;
using LifePuzzle.Domain.Households;

namespace LifePuzzle.Application.Mapping;

public static class HouseholdMapping
{
    public static HouseholdResponse ToResponse(this Household household) =>
        new(household.Id, household.Name, household.CreatedAtUtc, household.UpdatedAtUtc);
}
