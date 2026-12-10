using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Realtime;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.GroceryLists;
using LifePuzzle.Domain.GroceryLists;

namespace LifePuzzle.Application.Services.MoveGroceryItem;

/// <summary>
/// Moves an item to a category and position. Last write wins: two members moving items at once leave the later order.
/// </summary>
public sealed class MoveGroceryItemService(
    IGroceryListRepository listRepository,
    IGroceryItemRepository itemRepository,
    IGroceryListNotifier notifier)
    : IMoveGroceryItemService
{
    public async Task<Result<GroceryItemsReorderedEvent>> ExecuteAsync(MoveGroceryItemCommand request, CancellationToken cancellationToken)
    {
        var list = await listRepository.GetAsync(request.Key.List.HouseholdId, request.Key.List.GroceryListId, cancellationToken);
        if (list is null)
        {
            return Result.Failure<GroceryItemsReorderedEvent>(GroceryListErrors.NotFound(request.Key.List.GroceryListId));
        }

        var item = await itemRepository.GetAsync(list.Id, request.Key.GroceryItemId, cancellationToken);
        if (item is null)
        {
            return Result.Failure<GroceryItemsReorderedEvent>(GroceryListErrors.ItemNotFound(request.Key.GroceryItemId));
        }

        var sourceCategory = item.Category;
        var targetCategory = GroceryListMapping.ParseCategory(request.Body.Category);

        var targetGroup = await itemRepository.GetGroupAsync(list.Id, targetCategory, cancellationToken);
        var sourceGroup = sourceCategory == targetCategory
            ? targetGroup
            : await itemRepository.GetGroupAsync(list.Id, sourceCategory, cancellationToken);

        var reordered = GroceryItemOrdering.Move(item, targetCategory, request.Body.Position, targetGroup, sourceGroup);
        await itemRepository.SaveChangesAsync(cancellationToken);

        var response = new GroceryItemsReorderedEvent(list.HouseholdId, list.Id, reordered.Select(GroceryListMapping.ToResponse).ToList());
        await notifier.GroceryItemsReorderedAsync(response);
        return response;
    }
}
