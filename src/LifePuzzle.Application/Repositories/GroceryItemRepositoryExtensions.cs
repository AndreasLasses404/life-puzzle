namespace LifePuzzle.Application.Repositories;

public static class GroceryItemRepositoryExtensions
{
    /// <summary>The item counts of one list.</summary>
    public static async Task<GroceryItemCounts> GetCountsAsync(
        this IGroceryItemRepository itemRepository,
        Guid groceryListId,
        CancellationToken cancellationToken)
    {
        var counts = await itemRepository.GetCountsAsync([groceryListId], cancellationToken);
        return counts.GetValueOrDefault(groceryListId, GroceryItemCounts.None);
    }
}
