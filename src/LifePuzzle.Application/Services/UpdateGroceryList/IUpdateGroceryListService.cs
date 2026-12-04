using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Application.Services.UpdateGroceryList;

public interface IUpdateGroceryListService : IService<UpdateGroceryListCommand, GroceryListResponse>
{
}
