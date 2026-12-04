using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Application.Services.CreateGroceryItem;

public interface ICreateGroceryItemService : IService<CreateGroceryItemCommand, GroceryItemResponse>
{
}
