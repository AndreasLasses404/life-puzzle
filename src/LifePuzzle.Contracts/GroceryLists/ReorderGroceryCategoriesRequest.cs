using System.ComponentModel.DataAnnotations;

namespace LifePuzzle.Contracts.GroceryLists;

public sealed class ReorderGroceryCategoriesRequest
{
    /// <summary>Every category id of the list, exactly once each, in the wanted order.</summary>
    [Required]
    public IReadOnlyList<Guid> CategoryIds { get; init; } = [];
}
