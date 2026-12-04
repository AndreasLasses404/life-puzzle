using LifePuzzle.Application.Common;
using LifePuzzle.Domain.Members;

namespace LifePuzzle.Application.Queries.GetHouseholdMembership;

/// <summary>
/// The user's role in the household, or Household.NotFound when they are not a member, so the
/// household "doesn't exist" for them. Takes the user explicitly, for callers outside an HTTP request
/// (realtime hub invocations); within a request use <c>IGetHouseholdAccessQuery</c>.
/// </summary>
public interface IGetHouseholdMembershipQuery : IQuery<HouseholdMembershipRequest, MemberRole>
{
}
