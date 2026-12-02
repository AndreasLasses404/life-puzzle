using LifePuzzle.Application.Common;
using LifePuzzle.Domain.Members;

namespace LifePuzzle.Application.Queries.GetHouseholdAccess;

/// <summary>
/// The single access rule for everything under a household: the signed-in user must be a member
/// (otherwise the household "doesn't exist" for them), and the owner when the action requires it.
/// </summary>
public interface IGetHouseholdAccessQuery : IQuery<HouseholdAccessRequest, MemberRole>
{
}
