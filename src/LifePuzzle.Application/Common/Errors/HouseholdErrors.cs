namespace LifePuzzle.Application.Common.Errors;

public static class HouseholdErrors
{
    public static Error NotFound(Guid householdId) =>
        Error.NotFound("Household.NotFound", $"No household was found with id '{householdId}'.");
}
