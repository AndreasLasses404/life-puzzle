namespace LifePuzzle.Contracts.Pantry;

/// <param name="StoragePlace">"Fridge", "Freezer" or "Cupboard"; null when not given.</param>
/// <param name="FrozenOn">When the item was frozen; only set for "Freezer" items.</param>
/// <param name="DaysUntilExpiry">BestBefore minus today's UTC date in days: 0 today, 1 tomorrow, negative when past; null without a BestBefore.</param>
/// <param name="IsExpiringSoon">True when BestBefore is set and DaysUntilExpiry is 3 or less (including already expired).</param>
public sealed record PantryItemResponse(
    Guid Id,
    Guid HouseholdId,
    string Name,
    decimal Quantity,
    string? Unit,
    string? StoragePlace,
    DateOnly? FrozenOn,
    DateOnly? BestBefore,
    int? DaysUntilExpiry,
    bool IsExpiringSoon,
    decimal? LowStockThreshold,
    bool IsLowStock,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? UpdatedAtUtc);
