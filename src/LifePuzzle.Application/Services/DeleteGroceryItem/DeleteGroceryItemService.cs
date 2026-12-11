using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Realtime;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Application.Services.DeleteGroceryItem;

public sealed class DeleteGroceryItemService(
    IGroceryListRepository listRepository,
    IGroceryItemRepository itemRepository,
    IGroceryListNotifier notifier)
    : IDeleteGroceryItemService
{
    public async Task<Result<Unit>> ExecuteAsync(GroceryItemKey request, CancellationToken cancellationToken)
    {
        var list = await listRepository.GetAsync(request.List.HouseholdId, request.List.GroceryListId, cancellationToken);
        if (list is null)
        {
            return Result.Failure<Unit>(GroceryListErrors.NotFound(request.List.GroceryListId));
        }

        if (list.IsDone)
        {
            return Result.Failure<Unit>(GroceryListErrors.Done());
        }

        var item = await itemRepository.GetAsync(list.Id, request.GroceryItemId, cancellationToken);
        if (item is null)
        {
            return Result.Failure<Unit>(GroceryListErrors.ItemNotFound(request.GroceryItemId));
        }

        itemRepository.Remove(item);
        await itemRepository.SaveChangesAsync(cancellationToken);

        await notifier.GroceryItemDeletedAsync(new GroceryItemDeletedEvent(list.HouseholdId, list.Id, item.Id));
        return Unit.Value;
    }
}
