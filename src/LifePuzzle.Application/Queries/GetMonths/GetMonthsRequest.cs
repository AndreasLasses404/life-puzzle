using LifePuzzle.Application.Common;

namespace LifePuzzle.Application.Queries.GetMonths;

public sealed record GetMonthsRequest(Guid HouseholdId, PagedRequest Paging);
