using System.ComponentModel.DataAnnotations;

namespace LifePuzzle.Contracts.GroceryLists;

/// <summary>Moves an item to a category of its list (null = uncategorised) and a zero-based position within it.</summary>
public sealed class MoveGroceryItemRequest
{
    /// <summary>The id of one of the list's categories to move the item into; null for the uncategorised group.</summary>
    public Guid? CategoryId { get; init; }

    /// <summary>The zero-based index in the target group. A position past the end puts the item last.</summary>
    [Range(0, int.MaxValue)]
    public int Position { get; init; }
}
