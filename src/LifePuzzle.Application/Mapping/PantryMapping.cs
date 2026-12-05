using LifePuzzle.Contracts.Pantry;
using LifePuzzle.Domain.Pantry;

namespace LifePuzzle.Application.Mapping;

public static class PantryMapping
{
    public static PantryItemResponse ToResponse(this PantryItem item) =>
        new(
            item.Id,
            item.HouseholdId,
            item.Name,
            item.Quantity,
            item.Unit,
            item.Location,
            item.BestBefore,
            item.LowStockThreshold,
            item.IsLowStock,
            item.CreatedAtUtc,
            item.UpdatedAtUtc);
}
