namespace LifePuzzle.Domain.GroceryLists;

/// <summary>
/// Moves grocery items between positions and categories. Pure in-memory logic over the loaded group items,
/// so it can be tested without a database.
/// </summary>
public static class GroceryItemOrdering
{
    /// <summary>
    /// Moves <paramref name="item"/> to <paramref name="targetCategory"/> at <paramref name="position"/>
    /// (a position past the end puts it last) and renumbers the target group, and the source group when the
    /// category changed, to 0..n-1. The other items keep their relative order.
    /// </summary>
    /// <param name="targetGroup">The items currently in the target category (may include <paramref name="item"/>).</param>
    /// <param name="sourceGroup">The items currently in the item's category; only used when the category changes (may include <paramref name="item"/>).</param>
    /// <returns>The target group in its new order, followed by the source group in its new order when it differs.</returns>
    public static IReadOnlyList<GroceryItem> Move(
        GroceryItem item,
        GroceryCategory? targetCategory,
        int position,
        IEnumerable<GroceryItem> targetGroup,
        IEnumerable<GroceryItem> sourceGroup)
    {
        var sourceCategoryId = item.CategoryId;

        var target = InOrder(targetGroup, item);
        var index = Math.Clamp(position, 0, target.Count);
        target.Insert(index, item);
        item.MoveTo(targetCategory, index);
        Renumber(target);

        if (sourceCategoryId == targetCategory?.Id)
        {
            return target;
        }

        var source = InOrder(sourceGroup, item);
        Renumber(source);
        return [.. target, .. source];
    }

    private static List<GroceryItem> InOrder(IEnumerable<GroceryItem> group, GroceryItem except) =>
        group
            .Where(i => i.Id != except.Id)
            .OrderBy(i => i.Position)
            .ThenBy(i => i.CreatedAtUtc)
            .ThenBy(i => i.Id)
            .ToList();

    private static void Renumber(List<GroceryItem> ordered)
    {
        for (var i = 0; i < ordered.Count; i++)
        {
            ordered[i].SetPosition(i);
        }
    }
}
