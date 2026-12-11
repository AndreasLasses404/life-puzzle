using LifePuzzle.Application.Common;
using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Application.Mapping;
using LifePuzzle.Application.Realtime;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Application.Services.UpdateGroceryList;

public sealed class UpdateGroceryListService(
    IGroceryListRepository listRepository,
    IGroceryItemRepository itemRepository,
    IGroceryListNotifier notifier)
    : IUpdateGroceryListService
{
    public async Task<Result<GroceryListResponse>> ExecuteAsync(UpdateGroceryListCommand request, CancellationToken cancellationToken)
    {
        var list = await listRepository.GetAsync(request.Key.HouseholdId, request.Key.GroceryListId, cancellationToken);
        if (list is null)
        {
            return Result.Failure<GroceryListResponse>(GroceryListErrors.NotFound(request.Key.GroceryListId));
        }

        list.Rename(request.Body.Name);
        await listRepository.SaveChangesAsync(cancellationToken);

        var response = list.ToResponse(await itemRepository.GetCountsAsync(list.Id, cancellationToken));
        await notifier.GroceryListUpdatedAsync(response);
        return response;
    }
}
