using System.ComponentModel.DataAnnotations;
using LifePuzzle.Contracts.Common;

namespace LifePuzzle.Contracts.Pantry;

public sealed class CreatePantryItemRequest : IValidatableObject
{
    [Required]
    [MaxLength(100)]
    public string Name { get; init; } = string.Empty;

    [Quantity]
    public decimal Quantity { get; init; }

    [MaxLength(20)]
    public string? Unit { get; init; }

    /// <summary>"Fridge", "Freezer" or "Cupboard"; null when not given.</summary>
    [AllowedValues("Fridge", "Freezer", "Cupboard", null)]
    public string? StoragePlace { get; init; }

    /// <summary>When the item was frozen. Only allowed when StoragePlace is "Freezer".</summary>
    public DateOnly? FrozenOn { get; init; }

    public DateOnly? BestBefore { get; init; }

    [Quantity]
    public decimal? LowStockThreshold { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext) =>
        FrozenOnRule.Validate(StoragePlace, FrozenOn);
}
