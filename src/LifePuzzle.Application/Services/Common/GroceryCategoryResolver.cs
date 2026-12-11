using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Domain.GroceryLists;

namespace LifePuzzle.Application.Services.Common;

/// <summary>The category an item should use, and whether resolving it had to create it (not yet saved).</summary>
internal sealed record ResolvedCategory(GroceryCategory? Category, bool Created);

/// <summary>
/// Turns the free-text category name of an item request into a category of the list: an existing one
/// (matched ignoring case) or a new one added at the end of the order. Null or whitespace means none.
/// </summary>
internal static class GroceryCategoryResolver
{
    /// <remarks>A new category is only added to the repository, so it is saved together with the item.</remarks>
    public static async Task<Result<ResolvedCategory>> ResolveCategoryAsync(
        this IGroceryCategoryRepository categoryRepository,
        Guid groceryListId,
        string? name,
        CancellationToken cancellationToken)
    {
        var trimmed = name?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return new ResolvedCategory(null, Created: false);
        }

        if (trimmed.Length > GroceryCategory.MaxNameLength)
        {
            return Result.Failure<ResolvedCategory>(GroceryListErrors.InvalidCategoryName());
        }

        var categories = await categoryRepository.GetByListAsync(groceryListId, cancellationToken);
        var normalized = GroceryCategory.Normalize(trimmed);
        var existing = categories.FirstOrDefault(c => c.NormalizedName == normalized);
        if (existing is not null)
        {
            return new ResolvedCategory(existing, Created: false);
        }

        if (categories.Count >= GroceryCategory.MaxPerList)
        {
            return Result.Failure<ResolvedCategory>(GroceryListErrors.CategoriesFull());
        }

        var created = GroceryCategory.Create(groceryListId, trimmed, categories.Count);
        categoryRepository.Add(created);
        return new ResolvedCategory(created, Created: true);
    }
}
