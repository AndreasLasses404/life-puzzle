using LifePuzzle.Application.Common;

namespace LifePuzzle.Application.Queries.GetMembers;

public sealed record GetMembersRequest(Guid HouseholdId, PagedRequest Paging);
