using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Households;
using LifePuzzle.Domain.Households;

namespace LifePuzzle.Application.Mapping;

public static class HouseholdMapping
{
    public static HouseholdResponse ToResponse(this Household household, HouseholdMembership caller) =>
        new(household.Id, household.Name, household.Currency, caller.Role.ToString(), caller.MemberId, household.CreatedAtUtc, household.UpdatedAtUtc);
}
