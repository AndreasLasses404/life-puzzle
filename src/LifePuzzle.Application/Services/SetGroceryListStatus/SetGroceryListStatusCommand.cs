using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Application.Services.SetGroceryListStatus;

public sealed record SetGroceryListStatusCommand(GroceryListKey Key, SetGroceryListStatusRequest Body);
