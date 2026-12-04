using System.ComponentModel.DataAnnotations;

namespace LifePuzzle.Contracts.GroceryLists;

public sealed class CreateGroceryListRequest
{
    [Required]
    [MaxLength(100)]
    public string Name { get; init; } = string.Empty;
}
