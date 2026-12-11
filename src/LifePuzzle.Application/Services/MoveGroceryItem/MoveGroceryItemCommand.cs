using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Application.Services.MoveGroceryItem;

public sealed record MoveGroceryItemCommand(GroceryItemKey Key, MoveGroceryItemRequest Body);
