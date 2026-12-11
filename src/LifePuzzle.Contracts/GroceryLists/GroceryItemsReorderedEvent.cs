namespace LifePuzzle.Contracts.GroceryLists;

/// <summary>
/// Response of the move endpoint and the realtime event <c>GroceryItemsReordered</c>: the full items of the target
/// category and, when the item changed category, of the source category too, in their new order. Clients upsert by id.
/// </summary>
public sealed record GroceryItemsReorderedEvent(Guid HouseholdId, Guid GroceryListId, IReadOnlyList<GroceryItemResponse> Items);
