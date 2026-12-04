using LifePuzzle.Domain.Common;
using LifePuzzle.Domain.Exceptions;

namespace LifePuzzle.Domain.GroceryLists;

/// <summary>One thing to buy on a <see cref="GroceryList"/>, ticked off once it is in the basket.</summary>
public sealed class GroceryItem : AuditableEntity
{
    public const int MaxNameLength = 200;
    public const int MaxQuantityLength = 50;

    public Guid GroceryListId { get; private set; }

    public string Name { get; private set; }

    /// <summary>Free text such as "2", "500 g" or "1 pack"; null when not given.</summary>
    public string? Quantity { get; private set; }

    public bool IsChecked { get; private set; }

    private GroceryItem(Guid id, Guid groceryListId)
        : base(id)
    {
        GroceryListId = groceryListId;
        Name = string.Empty;
    }

    // EF Core materialization.
    private GroceryItem()
    {
        Name = string.Empty;
    }

    public static GroceryItem Create(Guid groceryListId, string name, string? quantity)
    {
        var item = new GroceryItem(Guid.NewGuid(), groceryListId);
        item.Update(name, quantity, isChecked: false);
        return item;
    }

    public void Update(string name, string? quantity, bool isChecked)
    {
        Name = Guard.RequiredText(name, MaxNameLength, "Name");
        Quantity = NormalizeQuantity(quantity);
        IsChecked = isChecked;
    }

    private static string? NormalizeQuantity(string? quantity)
    {
        if (string.IsNullOrWhiteSpace(quantity))
        {
            return null;
        }

        var trimmed = quantity.Trim();
        if (trimmed.Length > MaxQuantityLength)
        {
            throw new DomainException($"Quantity cannot exceed {MaxQuantityLength} characters.");
        }

        return trimmed;
    }
}
