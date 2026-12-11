namespace LifePuzzle.Contracts.GroceryLists;

/// <summary>
/// A list with all its items (bounded by the per-list item limit), oldest item first, and all its
/// categories in their stored order, including categories no item uses.
/// </summary>
public sealed record GroceryListDetailResponse(
    Guid Id,
    Guid HouseholdId,
    string Name,
    Guid? ShopperMemberId,
    string Status,
    DateTimeOffset? CompletedAtUtc,
    Guid? CompletedByMemberId,
    IReadOnlyList<GroceryCategoryResponse> Categories,
    IReadOnlyList<GroceryItemResponse> Items,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? UpdatedAtUtc);
