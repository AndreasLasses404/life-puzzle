using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Application.Services.MoveGroceryItem;

public interface IMoveGroceryItemService : IService<MoveGroceryItemCommand, GroceryItemsReorderedEvent>
{
}
