using LifePuzzle.Application.Common;

namespace LifePuzzle.Application.Queries.GetGroceryLists;

/// <param name="Status">Only lists with this status ("Active" or "Done"); null returns all lists.</param>
public sealed record GetGroceryListsRequest(Guid HouseholdId, PagedRequest Paging, string? Status = null);
