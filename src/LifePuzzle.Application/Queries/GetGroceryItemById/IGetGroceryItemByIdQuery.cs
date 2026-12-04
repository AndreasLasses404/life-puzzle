using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Application.Queries.GetGroceryItemById;

public interface IGetGroceryItemByIdQuery : IQuery<GroceryItemKey, GroceryItemResponse>
{
}
