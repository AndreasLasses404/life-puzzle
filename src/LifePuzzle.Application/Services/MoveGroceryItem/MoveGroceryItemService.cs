using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Common.Exceptions;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Realtime;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.GroceryLists;
using LifePuzzle.Domain.GroceryLists;

namespace LifePuzzle.Application.Services.MoveGroceryItem;

/// <summary>
/// Moves an item to a category of its list and a position. Last write wins: two members moving items at once leave
/// the later order.
/// </summary>
public sealed class MoveGroceryItemService(
    IGroceryListRepository listRepository,
    IGroceryCategoryRepository categoryRepository,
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

        if (list.IsDone)
        {
            return Result.Failure<GroceryItemsReorderedEvent>(GroceryListErrors.Done());
        }

        var item = await itemRepository.GetAsync(list.Id, request.Key.GroceryItemId, cancellationToken);
        if (item is null)
        {
            return Result.Failure<GroceryItemsReorderedEvent>(GroceryListErrors.ItemNotFound(request.Key.GroceryItemId));
        }

        GroceryCategory? targetCategory = null;
        if (request.Body.CategoryId is { } categoryId)
        {
            targetCategory = await categoryRepository.GetAsync(list.Id, categoryId, cancellationToken);
            if (targetCategory is null)
            {
                return Result.Failure<GroceryItemsReorderedEvent>(GroceryListErrors.CategoryNotFound(categoryId));
            }
        }

        var sourceCategoryId = item.CategoryId;
        var targetGroup = await itemRepository.GetGroupAsync(list.Id, targetCategory?.Id, cancellationToken);
        var sourceGroup = sourceCategoryId == targetCategory?.Id
            ? targetGroup
            : await itemRepository.GetGroupAsync(list.Id, sourceCategoryId, cancellationToken);

        var reordered = GroceryItemOrdering.Move(item, targetCategory, request.Body.Position, targetGroup, sourceGroup);
        try
        {
            await itemRepository.SaveChangesAsync(cancellationToken);
        }
        catch (PersistenceConflictException)
        {
            // Another request deleted the target category in the meantime.
            return Result.Failure<GroceryItemsReorderedEvent>(GroceryListErrors.CategoryConflict());
        }

        var response = new GroceryItemsReorderedEvent(list.HouseholdId, list.Id, reordered.Select(GroceryListMapping.ToResponse).ToList());
        await notifier.GroceryItemsReorderedAsync(response);
        return response;
    }
}
