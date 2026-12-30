using LifePuzzle.Domain.Common;
using LifePuzzle.Domain.Exceptions;

namespace LifePuzzle.Domain.GroceryLists;

/// <summary>
/// A free-text section of one <see cref="GroceryList"/> (such as "Dairy") that items are grouped under.
/// Categories are ordered by <see cref="Position"/>, which is dense (0..n-1) within a list, and are unique
/// within a list ignoring case.
/// </summary>
public sealed class GroceryCategory : AuditableEntity
{
    public const int MaxNameLength = 50;

    /// <summary>Upper bound on categories in one list, so a list (and its detail response) stays bounded.</summary>
    public const int MaxPerList = 50;

    public Guid GroceryListId { get; private set; }

    /// <summary>The trimmed name as the member typed it.</summary>
    public string Name { get; private set; }

    /// <summary>The name used for the per-list uniqueness check (trimmed, upper-cased invariantly).</summary>
    public string NormalizedName { get; private set; }

    /// <summary>Zero-based place in the list's category order.</summary>
    public int Position { get; private set; }

    private GroceryCategory(Guid id, Guid groceryListId)
        : base(id)
    {
        GroceryListId = groceryListId;
        Name = string.Empty;
        NormalizedName = string.Empty;
    }

    // EF Core materialization.
    private GroceryCategory()
    {
        Name = string.Empty;
        NormalizedName = string.Empty;
    }

    public static GroceryCategory Create(Guid groceryListId, string name, int position)
    {
        var category = new GroceryCategory(Guid.NewGuid(), groceryListId);
        category.SetName(name);
        category.MoveTo(position);
        return category;
    }

    /// <summary>The key two names are compared by, so "dairy" and " Dairy " are the same category.</summary>
    public static string Normalize(string name) => name.Trim().ToUpperInvariant();

    /// <summary>Gives the category a new name under the same rules as <see cref="Create"/>; its position is unchanged.</summary>
    public void Rename(string name) => SetName(name);

    public void MoveTo(int position)
    {
        if (position < 0)
        {
            throw new DomainException("Category position cannot be negative.");
        }

        Position = position;
    }

    private void SetName(string name)
    {
        var trimmed = Guard.RequiredText(name, MaxNameLength, "Category name");
        Name = trimmed;
        NormalizedName = Normalize(trimmed);
    }
}
