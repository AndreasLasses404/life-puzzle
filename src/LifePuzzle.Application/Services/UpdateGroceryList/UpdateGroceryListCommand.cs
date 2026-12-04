using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Application.Services.UpdateGroceryList;

public sealed record UpdateGroceryListCommand(GroceryListKey Key, UpdateGroceryListRequest Body);
