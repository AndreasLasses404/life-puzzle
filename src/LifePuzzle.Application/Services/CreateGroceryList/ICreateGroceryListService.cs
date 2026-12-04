using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Application.Services.CreateGroceryList;

public interface ICreateGroceryListService : IService<CreateGroceryListCommand, GroceryListResponse>
{
}
