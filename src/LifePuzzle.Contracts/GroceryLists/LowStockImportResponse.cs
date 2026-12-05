namespace LifePuzzle.Contracts.GroceryLists;

/// <summary>The items a low-stock import added to the list (empty when nothing was missing).</summary>
public sealed record LowStockImportResponse(IReadOnlyList<GroceryItemResponse> AddedItems);
