using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Common;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Application.Queries.GetGroceryItems;

public interface IGetGroceryItemsQuery : IQuery<GetGroceryItemsRequest, PagedResponse<GroceryItemResponse>>
{
}
