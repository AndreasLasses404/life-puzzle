using LifePuzzle.Contracts.Pantry;

namespace LifePuzzle.Application.Services.CreatePantryItem;

public sealed record CreatePantryItemCommand(Guid HouseholdId, CreatePantryItemRequest Body);
