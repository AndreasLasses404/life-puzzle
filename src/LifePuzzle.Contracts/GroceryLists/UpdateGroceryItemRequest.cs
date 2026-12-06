using System.ComponentModel.DataAnnotations;
using LifePuzzle.Contracts.Common;

namespace LifePuzzle.Contracts.GroceryLists;

/// <summary>Full replacement of an item, including whether it is ticked off and its pantry link (omitted = unlinked) and its category (omitted = none).</summary>
public sealed class UpdateGroceryItemRequest
{
    [Required]
    [MaxLength(200)]
    public string Name { get; init; } = string.Empty;

    [MaxLength(50)]
    public string? Quantity { get; init; }

    public bool IsChecked { get; init; }

    /// <summary>
    /// The aisle: "Produce", "Bakery", "MeatAndFish", "Dairy", "Frozen", "DryGoods", "Snacks", "Drinks", "Household" or "Other";
    /// null when not given.
    /// </summary>
    [AllowedValues("Produce", "Bakery", "MeatAndFish", "Dairy", "Frozen", "DryGoods", "Snacks", "Drinks", "Household", "Other", null)]
    public string? Category { get; init; }

    /// <summary>Links the item to the pantry item it restocks when the list is put away. Omit to leave it unlinked.</summary>
    public Guid? PantryItemId { get; init; }

    /// <summary>How much to add to the linked pantry item, in its unit. Defaults to 1 when linked.</summary>
    [Quantity(AllowZero = false)]
    public decimal? PantryQuantity { get; init; }
}
