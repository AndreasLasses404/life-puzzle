using LifePuzzle.Contracts.Pantry;
using LifePuzzle.Domain.Pantry;

namespace LifePuzzle.Application.Mapping;

public static class PantryMapping
{
    /// <summary>Today's date in UTC according to the injected clock.</summary>
    public static DateOnly Today(this TimeProvider timeProvider) =>
        DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

    public static PantryItemResponse ToResponse(this PantryItem item, DateOnly today) =>
        new(
            item.Id,
            item.HouseholdId,
            item.Name,
            item.Quantity,
            item.Unit,
            item.StoragePlace?.ToString(),
            item.FrozenOn,
            item.BestBefore,
            item.DaysUntilExpiry(today),
            item.IsExpiringSoon(today),
            item.LowStockThreshold,
            item.IsLowStock,
            item.CreatedAtUtc,
            item.UpdatedAtUtc);

    /// <summary>Parses a validated request value ("Fridge", "Freezer", "Cupboard" or null).</summary>
    public static StoragePlace? ParseStoragePlace(string? value) =>
        value is null ? null : Enum.Parse<StoragePlace>(value);
}
