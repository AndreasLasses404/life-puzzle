using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Realtime;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Application.Services.Common;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Application.Services.UpdateGroceryItem;

/// <summary>Last write wins: two members changing the same item at once leave the later change.</summary>
public sealed class UpdateGroceryItemService(
    IGroceryListRepository listRepository,
    IGroceryItemRepository itemRepository,
    IPantryItemRepository pantryRepository,
    IGroceryListNotifier notifier)
    : IUpdateGroceryItemService
{
    public async Task<Result<GroceryItemResponse>> ExecuteAsync(UpdateGroceryItemCommand request, CancellationToken cancellationToken)
    {
        var list = await listRepository.GetAsync(request.Key.List.HouseholdId, request.Key.List.GroceryListId, cancellationToken);
        if (list is null)
        {
            return Result.Failure<GroceryItemResponse>(GroceryListErrors.NotFound(request.Key.List.GroceryListId));
        }

        var item = await itemRepository.GetAsync(list.Id, request.Key.GroceryItemId, cancellationToken);
        if (item is null)
        {
            return Result.Failure<GroceryItemResponse>(GroceryListErrors.ItemNotFound(request.Key.GroceryItemId));
        }

        var link = await pantryRepository.ResolvePantryLinkAsync(
            list.HouseholdId,
            request.Body.PantryItemId,
            request.Body.PantryQuantity,
            cancellationToken);
        if (link.IsFailure)
        {
            return Result.Failure<GroceryItemResponse>(link.Error!);
        }

        var category = GroceryListMapping.ParseCategory(request.Body.Category);
        var categoryChanged = item.Category != category;
        var position = categoryChanged
            ? await itemRepository.GetNextPositionAsync(list.Id, category, cancellationToken)
            : item.Position;

        item.Update(request.Body.Name, request.Body.Quantity, request.Body.IsChecked, category, link.Value);
        if (categoryChanged)
        {
            // A new category puts the item at the end of it, like a newly created item.
            item.MoveTo(category, position);
        }

        await itemRepository.SaveChangesAsync(cancellationToken);

        var response = item.ToResponse();
        await notifier.GroceryItemUpdatedAsync(list.HouseholdId, response);
        return response;
    }
}
