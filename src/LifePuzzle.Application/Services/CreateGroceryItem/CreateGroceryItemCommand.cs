using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Application.Services.CreateGroceryItem;

public sealed record CreateGroceryItemCommand(GroceryListKey List, CreateGroceryItemRequest Body);
