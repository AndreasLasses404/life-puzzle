using System.ComponentModel.DataAnnotations;

namespace LifePuzzle.Contracts.GroceryLists;

/// <summary>Moves an item to a category (null = uncategorised) and a zero-based position within it.</summary>
public sealed class MoveGroceryItemRequest
{
    /// <summary>
    /// The target aisle: "Produce", "Bakery", "MeatAndFish", "Dairy", "Frozen", "DryGoods", "Snacks", "Drinks", "Household" or "Other";
    /// null for the uncategorised group.
    /// </summary>
    [AllowedValues("Produce", "Bakery", "MeatAndFish", "Dairy", "Frozen", "DryGoods", "Snacks", "Drinks", "Household", "Other", null)]
    public string? Category { get; init; }

    /// <summary>The zero-based index in the target group. A position past the end puts the item last.</summary>
    [Range(0, int.MaxValue)]
    public int Position { get; init; }
}
