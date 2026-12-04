namespace LifePuzzle.Contracts.GroceryLists;

/// <summary>Realtime event: a grocery list (and all its items) was deleted.</summary>
public sealed record GroceryListDeletedEvent(Guid HouseholdId, Guid GroceryListId);
