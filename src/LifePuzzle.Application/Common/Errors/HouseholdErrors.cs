namespace LifePuzzle.Application.Common.Errors;

public static class HouseholdErrors
{
    public static Error NotFound(Guid householdId) =>
        Error.NotFound("Household.NotFound", $"No household was found with id '{householdId}'.");

    public static Error OwnerRequired() =>
        Error.Forbidden("Household.OwnerRequired", "Only the household owner can do this.");

    public static Error CreationNotAllowed() =>
        Error.Forbidden("Household.CreationNotAllowed", "This account is not allowed to create households.");
}
