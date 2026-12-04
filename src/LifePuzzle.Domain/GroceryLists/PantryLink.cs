using LifePuzzle.Domain.Exceptions;
using LifePuzzle.Domain.Pantry;

namespace LifePuzzle.Domain.GroceryLists;

/// <summary>Ties a grocery item to the pantry item it restocks, and by how much (in the pantry item's unit).</summary>
public sealed record PantryLink
{
    public PantryLink(Guid pantryItemId, decimal quantity)
    {
        if (quantity <= 0 || quantity > PantryItem.MaxQuantity || decimal.Round(quantity, PantryItem.QuantityDecimals) != quantity)
        {
            throw new DomainException(
                $"Pantry quantity must be greater than 0 and at most {PantryItem.MaxQuantity} with at most {PantryItem.QuantityDecimals} decimals.");
        }

        PantryItemId = pantryItemId;
        Quantity = quantity;
    }

    public Guid PantryItemId { get; }

    public decimal Quantity { get; }
}
