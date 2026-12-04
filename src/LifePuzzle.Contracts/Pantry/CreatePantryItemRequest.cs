using System.ComponentModel.DataAnnotations;
using LifePuzzle.Contracts.Common;

namespace LifePuzzle.Contracts.Pantry;

public sealed class CreatePantryItemRequest
{
    [Required]
    [MaxLength(100)]
    public string Name { get; init; } = string.Empty;

    [Quantity]
    public decimal Quantity { get; init; }

    [MaxLength(20)]
    public string? Unit { get; init; }

    [MaxLength(50)]
    public string? Location { get; init; }

    public DateOnly? BestBefore { get; init; }

    [Quantity]
    public decimal? LowStockThreshold { get; init; }
}
