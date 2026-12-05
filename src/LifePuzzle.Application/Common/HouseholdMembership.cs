using LifePuzzle.Domain.Members;

namespace LifePuzzle.Application.Common;

/// <summary>Who a signed-in user is in one household: their member and its role.</summary>
public sealed record HouseholdMembership(Guid MemberId, MemberRole Role);
