using LifePuzzle.Application.Common;
using LifePuzzle.Contracts.Pantry;

namespace LifePuzzle.Application.Services.AdjustPantryItem;

public sealed record AdjustPantryItemCommand(PantryItemKey Key, AdjustPantryItemRequest Body);
