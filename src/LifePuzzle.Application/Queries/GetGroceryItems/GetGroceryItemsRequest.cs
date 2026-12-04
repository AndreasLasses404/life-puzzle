using LifePuzzle.Application.Common;

namespace LifePuzzle.Application.Queries.GetGroceryItems;

public sealed record GetGroceryItemsRequest(GroceryListKey List, PagedRequest Paging);
