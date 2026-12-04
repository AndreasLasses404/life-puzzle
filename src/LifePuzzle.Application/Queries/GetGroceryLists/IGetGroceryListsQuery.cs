using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Application.Queries.GetGroceryLists;

public interface IGetGroceryListsQuery : IQuery<GetGroceryListsRequest, PagedResponse<GroceryListResponse>>
{
}
