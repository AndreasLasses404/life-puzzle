using System.ComponentModel.DataAnnotations;

namespace LifePuzzle.Contracts.GroceryLists;

public sealed class CreateGroceryListRequest
{
    [Required]
    [MaxLength(100)]
    public string Name { get; init; } = string.Empty;

    /// <summary>Optional list of the same household to copy the items from (unticked, same order, no shopper).</summary>
    public Guid? CopyFromListId { get; init; }
}
