using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.GroceryLists;
using LifePuzzle.Domain.GroceryLists;

namespace LifePuzzle.Application.Mapping;

public static class GroceryListMapping
{
    public static GroceryListResponse ToResponse(this GroceryList list, GroceryItemCounts counts) =>
        new(
            list.Id,
            list.HouseholdId,
            list.Name,
            list.ShopperMemberId,
            list.Status.ToString(),
            list.CompletedAtUtc,
            list.CompletedByMemberId,
            counts.Total,
            counts.Checked,
            list.CreatedAtUtc,
            list.UpdatedAtUtc);

    public static GroceryListDetailResponse ToDetailResponse(
        this GroceryList list,
        IEnumerable<GroceryCategory> categories,
        IEnumerable<GroceryItem> items) =>
        new(
            list.Id,
            list.HouseholdId,
            list.Name,
            list.ShopperMemberId,
            list.Status.ToString(),
            list.CompletedAtUtc,
            list.CompletedByMemberId,
            categories.Select(ToResponse).ToList(),
            items.Select(ToResponse).ToList(),
            list.CreatedAtUtc,
            list.UpdatedAtUtc);

    public static GroceryCategoryResponse ToResponse(this GroceryCategory category) =>
        new(category.Id, category.GroceryListId, category.Name, category.Position);

    /// <summary>The item's category name needs <see cref="GroceryItem.Category"/> to be loaded or assigned.</summary>
    public static GroceryItemResponse ToResponse(this GroceryItem item) =>
        new(
            item.Id,
            item.GroceryListId,
            item.Name,
            item.Quantity,
            item.IsChecked,
            item.Category?.Name,
            item.Position,
            item.PantryItemId,
            item.PantryItemId is null ? null : item.PantryQuantity,
            item.CreatedAtUtc,
            item.UpdatedAtUtc);
}
