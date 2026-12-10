namespace LifePuzzle.Contracts.GroceryLists;

/// <summary>Realtime event: a grocery list's categories were put in a new order; carries all of them in that order.</summary>
public sealed record GroceryCategoriesReorderedEvent(Guid HouseholdId, Guid GroceryListId, IReadOnlyList<GroceryCategoryResponse> Categories);
