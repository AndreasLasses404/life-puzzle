using LifePuzzle.Contracts.Households;
using LifePuzzle.Domain.Households;
using LifePuzzle.Domain.Members;

namespace LifePuzzle.Application.Mapping;

public static class HouseholdMapping
{
    public static HouseholdResponse ToResponse(this Household household, MemberRole callerRole) =>
        new(household.Id, household.Name, callerRole.ToString(), household.CreatedAtUtc, household.UpdatedAtUtc);
}
