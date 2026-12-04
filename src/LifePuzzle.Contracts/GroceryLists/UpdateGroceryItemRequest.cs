using System.ComponentModel.DataAnnotations;

namespace LifePuzzle.Contracts.GroceryLists;

/// <summary>Full replacement of an item, including whether it is ticked off.</summary>
public sealed class UpdateGroceryItemRequest
{
    [Required]
    [MaxLength(200)]
    public string Name { get; init; } = string.Empty;

    [MaxLength(50)]
    public string? Quantity { get; init; }

    public bool IsChecked { get; init; }
}
