using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Application.Queries.GetGroceryListById;

public interface IGetGroceryListByIdQuery : IQuery<GroceryListKey, GroceryListDetailResponse>
{
}
