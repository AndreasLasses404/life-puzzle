using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Realtime;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Application.Services.UpdateGroceryItem;

/// <summary>Last write wins: two members changing the same item at once leave the later change.</summary>
public sealed class UpdateGroceryItemService(
    IGroceryListRepository listRepository,
    IGroceryItemRepository itemRepository,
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

        item.Update(request.Body.Name, request.Body.Quantity, request.Body.IsChecked);
        await itemRepository.SaveChangesAsync(cancellationToken);

        var response = item.ToResponse();
        await notifier.GroceryItemUpdatedAsync(list.HouseholdId, response);
        return response;
    }
}
