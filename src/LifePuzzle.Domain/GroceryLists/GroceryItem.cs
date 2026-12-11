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

    /// <summary>The pantry item this restocks when the list is put away; null when not linked.</summary>
    public Guid? PantryItemId { get; private set; }

    /// <summary>How much to add to the linked pantry item, in its unit; null when not linked.</summary>
    public decimal? PantryQuantity { get; private set; }

    /// <summary>The category of the same list this item is grouped under; null when not categorised.</summary>
    public Guid? CategoryId { get; private set; }

    /// <summary>The category named by <see cref="CategoryId"/>; only populated when loaded or assigned.</summary>
    public GroceryCategory? Category { get; private set; }

    /// <summary>
    /// Zero-based place among the items of the same list and <see cref="CategoryId"/> (null is its own group).
    /// Gaps are allowed; only <see cref="GroceryItemOrdering.Move"/> renumbers a group.
    /// </summary>
    public int Position { get; private set; }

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

    public static GroceryItem Create(
        Guid groceryListId,
        string name,
        string? quantity,
        GroceryCategory? category = null,
        PantryLink? pantryLink = null,
        int position = 0) =>
        CreateWithId(Guid.NewGuid(), groceryListId, name, quantity, category, pantryLink, position);

    /// <summary>
    /// Like <see cref="Create"/>, but with a caller-chosen id. Used when a batch of items must read back in a
    /// known order: items saved together share one creation time, so the id is the tie-breaker.
    /// </summary>
    public static GroceryItem CreateWithId(
        Guid id,
        Guid groceryListId,
        string name,
        string? quantity,
        GroceryCategory? category = null,
        PantryLink? pantryLink = null,
        int position = 0)
    {
        var item = new GroceryItem(id, groceryListId);
        item.Update(name, quantity, isChecked: false, category, pantryLink);
        item.Position = RequirePosition(position);
        return item;
    }

    public void Update(string name, string? quantity, bool isChecked, GroceryCategory? category = null, PantryLink? pantryLink = null)
    {
        Name = Guard.RequiredText(name, MaxNameLength, "Name");
        Quantity = NormalizeQuantity(quantity);
        IsChecked = isChecked;
        AssignCategory(category);
        PantryItemId = pantryLink?.PantryItemId;
        PantryQuantity = pantryLink?.Quantity;
    }

    /// <summary>Puts the item in <paramref name="category"/> at <paramref name="position"/>, without touching the other items.</summary>
    public void MoveTo(GroceryCategory? category, int position)
    {
        AssignCategory(category);
        Position = RequirePosition(position);
    }

    internal void SetPosition(int position) => Position = position;

    private void AssignCategory(GroceryCategory? category)
    {
        if (category is not null && category.GroceryListId != GroceryListId)
        {
            throw new DomainException("A grocery item can only use a category of its own list.");
        }

        Category = category;
        CategoryId = category?.Id;
    }

    private static int RequirePosition(int position) =>
        position >= 0 ? position : throw new DomainException("Position cannot be negative.");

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
