namespace LifePuzzle.Contracts.Pantry;

public sealed record PantryItemResponse(
    Guid Id,
    Guid HouseholdId,
    string Name,
    decimal Quantity,
    string? Unit,
    string? Location,
    DateOnly? BestBefore,
    decimal? LowStockThreshold,
    bool IsLowStock,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? UpdatedAtUtc);
