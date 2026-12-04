namespace LifePuzzle.Contracts.GroceryLists;

/// <summary>Realtime event: an item was removed from a grocery list.</summary>
public sealed record GroceryItemDeletedEvent(Guid HouseholdId, Guid GroceryListId, Guid GroceryItemId);
