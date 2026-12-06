using LifePuzzle.Application.Common;

namespace LifePuzzle.Application.Queries.GetPantryItems;

public sealed record GetPantryItemsRequest(
    Guid HouseholdId,
    bool LowStock,
    bool ExpiringSoon,
    bool NeedsAttention,
    string? StoragePlace,
    PagedRequest Paging);
