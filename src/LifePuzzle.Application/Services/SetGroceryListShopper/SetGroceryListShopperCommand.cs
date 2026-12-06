using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Application.Services.SetGroceryListShopper;

public sealed record SetGroceryListShopperCommand(GroceryListKey Key, SetGroceryListShopperRequest Body);
