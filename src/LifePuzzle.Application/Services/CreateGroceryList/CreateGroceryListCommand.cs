using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Application.Services.CreateGroceryList;

public sealed record CreateGroceryListCommand(Guid HouseholdId, CreateGroceryListRequest Body);
