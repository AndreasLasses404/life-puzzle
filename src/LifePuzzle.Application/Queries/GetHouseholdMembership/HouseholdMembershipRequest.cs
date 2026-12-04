namespace LifePuzzle.Application.Queries.GetHouseholdMembership;

/// <param name="UserId">The Firebase user id (token <c>sub</c>).</param>
public sealed record HouseholdMembershipRequest(Guid HouseholdId, string UserId);
