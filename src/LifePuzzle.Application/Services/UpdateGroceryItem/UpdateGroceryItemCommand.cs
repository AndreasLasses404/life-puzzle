using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Application.Services.UpdateGroceryItem;

public sealed record UpdateGroceryItemCommand(GroceryItemKey Key, UpdateGroceryItemRequest Body);
