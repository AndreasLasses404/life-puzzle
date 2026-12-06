using LifePuzzle.Contracts.GroceryLists;
using LifePuzzle.Domain.GroceryLists;

namespace LifePuzzle.Application.Mapping;

public static class GroceryListMapping
{
    public static GroceryListResponse ToResponse(this GroceryList list) =>
        new(list.Id, list.HouseholdId, list.Name, list.CreatedAtUtc, list.UpdatedAtUtc);

    public static GroceryListDetailResponse ToDetailResponse(this GroceryList list, IEnumerable<GroceryItem> items) =>
        new(list.Id, list.HouseholdId, list.Name, items.Select(ToResponse).ToList(), list.CreatedAtUtc, list.UpdatedAtUtc);

    public static GroceryItemResponse ToResponse(this GroceryItem item) =>
        new(
            item.Id,
            item.GroceryListId,
            item.Name,
            item.Quantity,
            item.IsChecked,
            item.PantryItemId,
            item.PantryItemId is null ? null : item.PantryQuantity,
            item.CreatedAtUtc,
            item.UpdatedAtUtc);
}
