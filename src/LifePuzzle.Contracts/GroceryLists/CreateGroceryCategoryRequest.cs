using System.ComponentModel.DataAnnotations;

namespace LifePuzzle.Contracts.GroceryLists;

public sealed class CreateGroceryCategoryRequest
{
    /// <summary>Free text, trimmed, at most 50 characters; unique within the list ignoring case.</summary>
    [Required]
    [MaxLength(50)]
    public string Name { get; init; } = string.Empty;
}
