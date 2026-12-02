namespace LifePuzzle.Application.Queries.GetHouseholdAccess;

public sealed record HouseholdAccessRequest(Guid HouseholdId, bool OwnerRequired);
