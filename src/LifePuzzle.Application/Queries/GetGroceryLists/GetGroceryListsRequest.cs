using LifePuzzle.Application.Common;

namespace LifePuzzle.Application.Queries.GetGroceryLists;

public sealed record GetGroceryListsRequest(Guid HouseholdId, PagedRequest Paging);
