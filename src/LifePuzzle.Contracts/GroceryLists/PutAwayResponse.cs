using LifePuzzle.Contracts.Pantry;

namespace LifePuzzle.Contracts.GroceryLists;

/// <summary>
/// The outcome of putting a list's ticked items away: the pantry items that were restocked
/// (with their new quantities) and the ticked items removed from the list.
/// </summary>
public sealed record PutAwayResponse(
    IReadOnlyList<PantryItemResponse> RestockedPantryItems,
    IReadOnlyList<Guid> RemovedGroceryItemIds);
