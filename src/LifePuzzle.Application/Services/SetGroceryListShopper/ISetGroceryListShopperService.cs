using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Application.Services.SetGroceryListShopper;

public interface ISetGroceryListShopperService : IService<SetGroceryListShopperCommand, GroceryListResponse>
{
}
