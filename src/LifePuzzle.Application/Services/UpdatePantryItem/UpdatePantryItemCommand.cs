using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Pantry;

namespace LifePuzzle.Application.Services.UpdatePantryItem;

public sealed record UpdatePantryItemCommand(PantryItemKey Key, UpdatePantryItemRequest Body);
