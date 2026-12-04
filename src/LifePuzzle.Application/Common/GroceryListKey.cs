namespace LifePuzzle.Application.Common;

public sealed record GroceryListKey(Guid HouseholdId, Guid GroceryListId);

public sealed record GroceryItemKey(GroceryListKey List, Guid GroceryItemId);
