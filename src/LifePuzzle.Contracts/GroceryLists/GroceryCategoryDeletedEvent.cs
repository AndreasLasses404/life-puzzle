namespace LifePuzzle.Contracts.GroceryLists;

/// <summary>Realtime event: a category was removed from a grocery list.</summary>
public sealed record GroceryCategoryDeletedEvent(Guid HouseholdId, Guid GroceryListId, Guid Id);
