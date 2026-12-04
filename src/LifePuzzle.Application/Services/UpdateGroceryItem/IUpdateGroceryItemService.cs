using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Application.Services.UpdateGroceryItem;

public interface IUpdateGroceryItemService : IService<UpdateGroceryItemCommand, GroceryItemResponse>
{
}
