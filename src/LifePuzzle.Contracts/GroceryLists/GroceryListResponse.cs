namespace LifePuzzle.Contracts.GroceryLists;

/// <summary>
/// A grocery list without its items. <c>ItemCount</c> is how many items it has and <c>CheckedItemCount</c> how many of
/// them are ticked.
/// </summary>
public sealed record GroceryListResponse(
    Guid Id,
    Guid HouseholdId,
    string Name,
    Guid? ShopperMemberId,
    string Status,
    DateTimeOffset? CompletedAtUtc,
    Guid? CompletedByMemberId,
    int ItemCount,
    int CheckedItemCount,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? UpdatedAtUtc);
